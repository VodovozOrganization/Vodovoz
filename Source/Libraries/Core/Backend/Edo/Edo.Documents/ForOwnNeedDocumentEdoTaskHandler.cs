using Edo.Common;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Documents.Services;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using MassTransit;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Codes.Pool;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Edo.Documents
{
	public class ForOwnNeedDocumentEdoTaskHandler : IDisposable
	{
		private readonly IUnitOfWork _uow;
		private readonly ILogger<ForOwnNeedDocumentEdoTaskHandler> _logger;
		private readonly ITrueMarkCodesValidator _trueMarkTaskCodesValidator;
		private readonly TransferRequestCreator _transferRequestCreator;
		private readonly ITrueMarkCodesPool _trueMarkCodesPool;
		private readonly ITrueMarkCodesPoolCodeProvider _trueMarkCodesPoolCodeProvider;
		private readonly IUpdDocumentBuilder _updDocumentBuilder;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly IUpdTransportCodeService _updTransportCodeService;
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeHierarchyService;

		public ForOwnNeedDocumentEdoTaskHandler(
			IUnitOfWork uow,
			ILogger<ForOwnNeedDocumentEdoTaskHandler> logger,
			ITrueMarkCodesValidator trueMarkTaskCodesValidator,
			TransferRequestCreator transferRequestCreator,
			ITrueMarkCodesPool trueMarkCodesPool,
			ITrueMarkCodesPoolCodeProvider trueMarkCodesPoolCodeProvider,
			IUpdDocumentBuilder updDocumentBuilder,
			EdoProblemRegistrar edoProblemRegistrar,
			IPublishEndpoint publishEndpoint,
			IUpdTransportCodeService updTransportCodeService,
			ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService
			)
		{
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_trueMarkTaskCodesValidator = trueMarkTaskCodesValidator ?? throw new ArgumentNullException(nameof(trueMarkTaskCodesValidator));
			_transferRequestCreator = transferRequestCreator ?? throw new ArgumentNullException(nameof(transferRequestCreator));
			_trueMarkCodesPool = trueMarkCodesPool ?? throw new ArgumentNullException(nameof(trueMarkCodesPool));
			_trueMarkCodesPoolCodeProvider = trueMarkCodesPoolCodeProvider ?? throw new ArgumentNullException(nameof(trueMarkCodesPoolCodeProvider));
			_updDocumentBuilder = updDocumentBuilder ?? throw new ArgumentNullException(nameof(updDocumentBuilder));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_updTransportCodeService = updTransportCodeService ?? throw new ArgumentNullException(nameof(updTransportCodeService));
			_trueMarkCodeHierarchyService = trueMarkCodeHierarchyService
				?? throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
		}

		public async Task HandleNewForOwnNeedsFormalDocument(
			DocumentEdoTask documentEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken)
		{
			if(!IsFormalDocument(documentEdoTask))
			{
				return;
			}

			object message = null;

			var order = documentEdoTask.FormalEdoRequest.Order;
			var reasonForLeaving = order.Client.ReasonForLeaving;

			if(reasonForLeaving is ReasonForLeaving.Resale)
			{
				throw new InvalidOperationException("Ошибочный вызов подготовки документа для собственных нужд " +
					"для заказа с причиной выбытия товара: перепродажа. Необходимо проверить алгоритм подготовки документов");
			}

			// Агрегатные коды сверяются до распределения кодов: сборщик подбирает коды по уже исправленным связям
			var excludedGroupCodeIds = new HashSet<int>();
			var rootTransportCodeIdsToDetach = new HashSet<int>();

			if(await ReconcileAggregateCodesAsync(
				documentEdoTask,
				excludedGroupCodeIds,
				rootTransportCodeIdsToDetach,
				trueMarkCodesChecker,
				cancellationToken))
			{
				// Ранее собранный документ устарел, первая сборка идёт по исправленным связям
				documentEdoTask.Upd = null;
			}

			bool isAllValid = true;
			int attempts = 5;
			TrueMarkTaskValidationResult taskValidationResult;

			do
			{
				if(!isAllValid)
				{
					attempts--;
				}

				documentEdoTask.UpdInventPositions.Clear();
				await _updDocumentBuilder.BuildForOwnNeedUpdDocumentAsync(documentEdoTask, excludedGroupCodeIds, cancellationToken);

				// проверить коды в ЧЗ, не валидные снова заменить кодами из пула
				trueMarkCodesChecker.ClearCache();
				taskValidationResult = await _trueMarkTaskCodesValidator.ValidateAsync(
					documentEdoTask,
					trueMarkCodesChecker,
					cancellationToken
				);

				isAllValid = taskValidationResult.IsAllValid;

				if(!isAllValid)
				{
					foreach(var codeResult in taskValidationResult.CodeResults)
					{
						if(codeResult.IsValid)
						{
							continue;
						}

						var isGroupCode = codeResult.EdoTaskItem.ProductCode.ResultCode?.ParentGroupCodeId != null;

						if(isGroupCode)
						{
							codeResult.EdoTaskItem.ProductCode.SourceCode = null;
							codeResult.EdoTaskItem.ProductCode.ResultCode = null;
							codeResult.EdoTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.New;
							codeResult.EdoTaskItem.ProductCode.Problem = ProductCodeProblem.Unscanned;
						}
						else
						{
							var productCode = codeResult.EdoTaskItem.ProductCode;
							var gtinNumber = productCode.ResultCode?.Gtin ?? productCode.SourceCode?.Gtin;

							var gtin = (
									from gtinEntity in _uow.Session.Query<GtinEntity>()
									where gtinEntity.GtinNumber == gtinNumber
									select gtinEntity
								)
								.FirstOrDefault();

							var newCode = await LoadCodeFromPool(gtin, GetOrderOrganizationInn(documentEdoTask), cancellationToken);
							codeResult.EdoTaskItem.ProductCode.ResultCode = newCode;
							codeResult.EdoTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;

							await _updTransportCodeService.DisaggregateCodeAsync(newCode, cancellationToken);
						}
					}

					//т.к. это невалидное состояние, то удаляем прошлый документ, чтобы он переформировался по-новой
					documentEdoTask.Upd = null;
				}
			} while(!isAllValid && attempts > 0);

			if(!isAllValid)
			{
				// регистрировать проблему
				throw new InvalidOperationException("Не удалось назначить коды");
			}

			if(taskValidationResult.ReadyToSell)
			{
				var customerDocument = await SendDocument(documentEdoTask, rootTransportCodeIdsToDetach, cancellationToken);
				documentEdoTask.Status = EdoTaskStatus.InProgress;
				documentEdoTask.Stage = DocumentEdoTaskStage.Sending;
				message = new OrderDocumentSendEvent { OrderDocumentId = customerDocument.Id };
			}
			else
			{
				// создать трансфер
				var iteration = await _transferRequestCreator.CreateTransferRequests(
					_uow,
					documentEdoTask,
					trueMarkCodesChecker,
					cancellationToken
				);
				documentEdoTask.Status = EdoTaskStatus.InProgress;
				documentEdoTask.Stage = DocumentEdoTaskStage.Transfering;
				message = new TransferRequestCreatedEvent { TransferIterationId = iteration.Id };
			}

			await _uow.SaveAsync(documentEdoTask, cancellationToken: cancellationToken);
			await _publishEndpoint.Publish(message, cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		public async Task HandleTransferedForOwnNeedsFormalDocument(
			DocumentEdoTask documentEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken
			)
		{
			// проверить коды в ЧЗ, не валидные снова заменить кодами из пула
			trueMarkCodesChecker.ClearCache();
			var taskValidationResult = await _trueMarkTaskCodesValidator.ValidateAsync(
				documentEdoTask,
				trueMarkCodesChecker,
				cancellationToken
			);

			if(!taskValidationResult.IsAllValid)
			{
				if(documentEdoTask.Stage == DocumentEdoTaskStage.New)
				{
					await _uow.SaveAsync(documentEdoTask, cancellationToken: cancellationToken);
					await _publishEndpoint.Publish(new DocumentTaskCreatedEvent { Id = documentEdoTask.Id }, cancellationToken);
					await _uow.CommitAsync(cancellationToken);
					return;
				}

				return;
			}

			if(!taskValidationResult.ReadyToSell)
			{
				var notReadyTaskItems = taskValidationResult.CodeResults.Where(x => !x.ReadyToSell)
					.Select(x => x.EdoTaskItem);
				await _edoProblemRegistrar.RegisterCustomProblem<HasNotTransferedCodesOnTransferComplete>(
					documentEdoTask.Id,
					notReadyTaskItems,
					cancellationToken
				);
				return;
			}

			var excludedGroupCodeIds = new HashSet<int>();
			var rootTransportCodeIdsToDetach = new HashSet<int>();

			if(await ReconcileAggregateCodesAsync(
				documentEdoTask,
				excludedGroupCodeIds,
				rootTransportCodeIdsToDetach,
				trueMarkCodesChecker,
				cancellationToken))
			{
				// Собранный документ устарел: задача возвращается на первую обработку и собирает его по исправленным связям
				documentEdoTask.Upd = null;
				documentEdoTask.Stage = DocumentEdoTaskStage.New;
				documentEdoTask.Status = EdoTaskStatus.New;

				await _uow.SaveAsync(documentEdoTask, cancellationToken: cancellationToken);
				await _publishEndpoint.Publish(new DocumentTaskCreatedEvent { Id = documentEdoTask.Id }, cancellationToken);
				await _uow.CommitAsync(cancellationToken);
				return;
			}

			await _updDocumentBuilder.BuildForOwnNeedUpdDocumentAsync(documentEdoTask, excludedGroupCodeIds, cancellationToken);

			var customerDocument = await SendDocument(documentEdoTask, rootTransportCodeIdsToDetach, cancellationToken);
			documentEdoTask.Status = EdoTaskStatus.InProgress;
			documentEdoTask.Stage = DocumentEdoTaskStage.Sending;
			var message = new OrderDocumentSendEvent { OrderDocumentId = customerDocument.Id };

			await _uow.SaveAsync(documentEdoTask, cancellationToken: cancellationToken);
			await _publishEndpoint.Publish(message, cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		private async Task<TrueMarkIdentificationCode> LoadCodeFromPool(
			GtinEntity gtin,
			string organizationInn,
			CancellationToken cancellationToken)
		{
			try
			{
				return await _trueMarkCodesPoolCodeProvider.TakeValidCodeAsync(
					_trueMarkCodesPool,
					gtin,
					organizationInn,
					cancellationToken);
			}
			catch(EdoCodePoolMissingCodeException ex)
			{
				throw new EdoProblemException(ex, new[]
				{
					new EdoProblemGtinItem
					{
						Gtin = gtin
					}
				});
			}
		}
		private static string GetOrderOrganizationInn(DocumentEdoTask documentEdoTask)
		{
			return documentEdoTask.FormalEdoRequest.Order.Contract.Organization.INN;
		}

		private bool IsFormalDocument(DocumentEdoTask edoTask)
		{
			switch(edoTask.DocumentType)
			{
				case EdoDocumentType.UPD:
					return true;
				case EdoDocumentType.Bill:
					return false;
				default:
					throw new EdoException($"Неизвестный тип документа {edoTask.DocumentType}.");
			}
		}

		/// <summary>
		/// Агрегатные коды на всех уровнях над кодами, которые укажет задача, по текущим связям
		/// </summary>
		private List<TrueMarkAnyCode> GetTaskAggregateCodes(DocumentEdoTask documentEdoTask) =>
			_trueMarkCodeHierarchyService
				.GetAggregateCodesContaining(_uow, documentEdoTask.Items.GetCodesToSpecify())
				.ToList();

		/// <summary>
		/// Сверка агрегатных кодов над кодами задачи с ЧЗ и приведение к ней базы с накоплением решений для документа
		/// </summary>
		/// <returns>Решение затрагивает собранный документ задачи</returns>
		private async Task<bool> ReconcileAggregateCodesAsync(
			DocumentEdoTask documentEdoTask,
			HashSet<int> excludedGroupCodeIds,
			HashSet<int> rootTransportCodeIdsToDetach,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken)
		{
			var aggregateCodes = GetTaskAggregateCodes(documentEdoTask);

			if(!aggregateCodes.Any())
			{
				return false;
			}

			var reconciliations = await _trueMarkCodeHierarchyService.ReconcileAggregateCodesAsync(
				aggregateCodes,
				await trueMarkCodesChecker.GetItemsStatusesAsync(cancellationToken),
				cancellationToken);

			// Упаковки документа берутся до применения: удаление упаковки снимает ссылки документа на неё
			var documentGroupCodeIds = GetDocumentGroupCodeIds(documentEdoTask);

			// Паллеты, которые документ указывает целиком, тоже определяются до применения: оно меняет связи
			var wholeDocumentRootTransportCodeIds = documentEdoTask.Upd == null
				? Array.Empty<int>()
				: _updTransportCodeService.GetCompleteRootTransportCodeIds(documentEdoTask);

			var isWholeDocumentTransportCodeAffected = wholeDocumentRootTransportCodeIds.Any()
				&& reconciliations.Any(x => x.Code.IsTrueMarkTransportCode
					&& (x.IsUnfit || x.ChildrenToUnlink.Any())
					&& wholeDocumentRootTransportCodeIds.Contains(
						_trueMarkCodeHierarchyService.GetParentGroupCode(_uow, x.Code).TrueMarkTransportCode.Id));

			var applyResult = await _trueMarkCodeHierarchyService.ApplyAggregateCodesReconciliationAsync(
				_uow,
				reconciliations,
				documentEdoTask.Id,
				documentEdoTask.FormalEdoRequest.Order.Id,
				cancellationToken);

			excludedGroupCodeIds.UnionWith(applyResult.ExcludedGroupCodeIds);
			rootTransportCodeIdsToDetach.UnionWith(applyResult.RootTransportCodeIdsToDetach);

			return isWholeDocumentTransportCodeAffected || reconciliations
				.Where(x => x.Code.IsTrueMarkGroupCode && (x.IsUnfit || x.ChildrenToUnlink.Any()))
				.Select(x => x.Code.TrueMarkGroupCode.Id)
				.Concat(applyResult.ExcludedGroupCodeIds)
				.Any(documentGroupCodeIds.Contains);
		}

		/// <summary>
		/// Id упаковок, указанных в собранном документе целиком, вместе с вложенными упаковками
		/// </summary>
		private static HashSet<int> GetDocumentGroupCodeIds(DocumentEdoTask documentEdoTask) =>
			new HashSet<int>((documentEdoTask.Upd?.InventPositions ?? Enumerable.Empty<UpdInventPosition>())
				.SelectMany(x => x.Codes)
				.Where(x => x.GroupCode != null)
				.SelectMany(x => x.GroupCode.GetAllCodes())
				.Where(x => x.IsTrueMarkGroupCode)
				.Select(x => x.TrueMarkGroupCode.Id));

		private async Task<OrderEdoDocument> SendDocument(
			DocumentEdoTask edoTask,
			IReadOnlyCollection<int> rootTransportCodeIdsToDetach,
			CancellationToken cancellationToken)
		{
			await _updTransportCodeService.DetachIncompleteTransportCodesAsync(edoTask, rootTransportCodeIdsToDetach, cancellationToken);
			edoTask.Stage = DocumentEdoTaskStage.Sending;

			var customerEdoDocument = new OrderEdoDocument
			{
				DocumentTaskId = edoTask.Id,
				DocumentType = edoTask.DocumentType,
				Status = EdoDocumentStatus.NotStarted,
				EdoType = EdoType.Taxcom,
				Type = OutgoingEdoDocumentType.Order
			};

			await _uow.SaveAsync(customerEdoDocument, cancellationToken: cancellationToken);
			return customerEdoDocument;
		}

		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
