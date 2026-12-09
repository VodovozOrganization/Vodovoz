using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Documents.Services;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using Edo.Problems.Exception.EdoExceptions;
using MassTransit;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Codes.Pool;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Edo.Documents
{
	public class ForResaleDocumentEdoTaskHandler : IDisposable
	{
		private readonly ILogger<ForResaleDocumentEdoTaskHandler> _logger;
		private readonly IUnitOfWork _uow;
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository;
		private readonly ITrueMarkCodesValidator _trueMarkTaskCodesValidator;
		private readonly TransferRequestCreator _transferRequestCreator;
		private readonly ITrueMarkCodesPool _trueMarkCodesPool;
		private readonly IUpdDocumentBuilder _updDocumentBuilder;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly IUpdTransportCodeService _updTransportCodeService;
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeHierarchyService;

		public ForResaleDocumentEdoTaskHandler(
			ILogger<ForResaleDocumentEdoTaskHandler> logger,
			IUnitOfWork uow,
			ITrueMarkCodeRepository trueMarkCodeRepository,
			ITrueMarkCodesValidator trueMarkTaskCodesValidator,
			TransferRequestCreator transferRequestCreator,
			ITrueMarkCodesPool trueMarkCodesPool,
			IUpdDocumentBuilder updDocumentBuilder,
			EdoProblemRegistrar edoProblemRegistrar,
			IPublishEndpoint publishEndpoint,
			IUpdTransportCodeService updTransportCodeService,
			ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_trueMarkCodeRepository = trueMarkCodeRepository ?? throw new ArgumentNullException(nameof(trueMarkCodeRepository));
			_trueMarkTaskCodesValidator = trueMarkTaskCodesValidator ?? throw new ArgumentNullException(nameof(trueMarkTaskCodesValidator));
			_transferRequestCreator = transferRequestCreator ?? throw new ArgumentNullException(nameof(transferRequestCreator));
			_trueMarkCodesPool = trueMarkCodesPool ?? throw new ArgumentNullException(nameof(trueMarkCodesPool));
			_updDocumentBuilder = updDocumentBuilder ?? throw new ArgumentNullException(nameof(updDocumentBuilder));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_updTransportCodeService = updTransportCodeService ?? throw new ArgumentNullException(nameof(updTransportCodeService));
			_trueMarkCodeHierarchyService = trueMarkCodeHierarchyService
				?? throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
		}

		public async Task HandleNewForResaleFormalDocument(
			DocumentEdoTask documentEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken
			)
		{
			object message = null;

			var order = documentEdoTask.FormalEdoRequest.Order;

			// До назначения итоговых кодов и запроса на перенос: занятый код задача указать не может
			await _trueMarkCodeHierarchyService.ThrowIfTaskCodesUsedInOtherOrdersAsync(
				_uow,
				documentEdoTask.Items,
				order.Id,
				cancellationToken);

			foreach(var taskItem in documentEdoTask.Items)
			{
				if(taskItem.ProductCode.ResultCode == null)
				{
					taskItem.ProductCode.ResultCode = taskItem.ProductCode.SourceCode;
					taskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
				}
			}

			trueMarkCodesChecker.ClearCache();
			var taskValidationResult = await _trueMarkTaskCodesValidator.ValidateAsync(
				documentEdoTask,
				trueMarkCodesChecker,
				cancellationToken
			);

			if(!taskValidationResult.IsAllValid)
			{
				var affectedCodes = taskValidationResult
					.CodeResults.Where(x => !x.IsValid)
					.Select(x => x.EdoTaskItem);
				throw new EdoProblemException(new ResaleHasInvalidCodesException(), affectedCodes);
			}

			// До сборки документа и запроса на перенос: связи кодов здесь не меняются
			var aggregateCodeReconciliations = await ReconcileAggregateCodesAsync(
				documentEdoTask,
				trueMarkCodesChecker,
				cancellationToken);

			if(taskValidationResult.ReadyToSell)
			{
				await CreateUpdDocument(documentEdoTask, aggregateCodeReconciliations, cancellationToken);

				var customerDocument = await SendDocument(documentEdoTask, cancellationToken);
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

		public async Task HandleTransferedForResaleFormalDocument(
			DocumentEdoTask documentEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken
			)
		{
			trueMarkCodesChecker.ClearCache();
			var taskValidationResult = await _trueMarkTaskCodesValidator.ValidateAsync(
				documentEdoTask,
				trueMarkCodesChecker,
				cancellationToken
			);

			if(!taskValidationResult.IsAllValid)
			{
				var invalidTaskItems = taskValidationResult.CodeResults.Where(x => !x.IsValid)
					.Select(x => x.EdoTaskItem);
				await _edoProblemRegistrar.RegisterCustomProblem<ResaleHasInvalidCodesOnTransferComplete>(
					documentEdoTask.Id,
					invalidTaskItems,
					cancellationToken
				);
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

			var aggregateCodeReconciliations = await ReconcileAggregateCodesAsync(
				documentEdoTask,
				trueMarkCodesChecker,
				cancellationToken);

			await CreateUpdDocument(documentEdoTask, aggregateCodeReconciliations, cancellationToken);

			var customerDocument = await SendDocument(documentEdoTask, cancellationToken);
			documentEdoTask.Status = EdoTaskStatus.InProgress;
			documentEdoTask.Stage = DocumentEdoTaskStage.Sending;
			var message = new OrderDocumentSendEvent { OrderDocumentId = customerDocument.Id };

			await _uow.SaveAsync(documentEdoTask, cancellationToken: cancellationToken);
			await _publishEndpoint.Publish(message, cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		private async Task<OrderEdoDocument> SendDocument(DocumentEdoTask edoTask, CancellationToken cancellationToken)
		{
			await _updTransportCodeService.DetachIncompleteTransportCodesAsync(edoTask, Array.Empty<int>(), cancellationToken);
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

		/// <summary>
		/// Сверка агрегатных кодов над кодами задачи с ЧЗ без изменения базы, конфликт - исключение
		/// </summary>
		private async Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesAsync(
			DocumentEdoTask documentEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken)
		{
			var aggregateCodes = _trueMarkCodeHierarchyService.GetAggregateCodesContaining(_uow, documentEdoTask.Items.GetCodesToSpecify());

			if(!aggregateCodes.Any())
			{
				return Array.Empty<TrueMarkAggregateCodeReconciliation>();
			}

			var reconciliations = await _trueMarkCodeHierarchyService.ReconcileAggregateCodesAsync(
				aggregateCodes,
				await trueMarkCodesChecker.GetItemsStatusesAsync(cancellationToken),
				cancellationToken);

			_trueMarkCodeHierarchyService.ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(_uow, reconciliations, Array.Empty<int>());

			return reconciliations;
		}

		private async Task CreateUpdDocument(
			DocumentEdoTask documentEdoTask,
			IReadOnlyList<TrueMarkAggregateCodeReconciliation> aggregateCodeReconciliations,
			CancellationToken cancellationToken)
		{
			if(documentEdoTask.Upd != null)
			{
				return;
			}

			var updDocument = _updDocumentBuilder.GetUpdDocumentWithoutCodes(documentEdoTask);

			var order = documentEdoTask.FormalEdoRequest.Order;

			var unprocessedCodes = documentEdoTask.Items.ToList();
			var groupCodesWithTaskItems = await TakeGroupCodesWithTaskItems(unprocessedCodes, cancellationToken);
			await MoveGroupCodesInActiveDocumentsToIndividualSelectionAsync(
				documentEdoTask,
				groupCodesWithTaskItems,
				unprocessedCodes,
				cancellationToken);
			MoveGroupCodesExcludedFromDocumentToIndividualSelection(
				documentEdoTask,
				aggregateCodeReconciliations,
				groupCodesWithTaskItems,
				unprocessedCodes);
			await _trueMarkCodeHierarchyService.ThrowIfGroupCodesHaveBottlesInOtherOrdersAsync(
				_uow,
				groupCodesWithTaskItems,
				order.Id,
				cancellationToken);
			var orderItemsByPriceDesc = order.OrderItems.OrderByDescending(x => x.Price).ToArray();
			
			var updInventPositions = new List<UpdInventPosition>();

			foreach(var orderItem in orderItemsByPriceDesc)
			{
				var codeItemsToAssign = new List<UpdProductCode>();
				var updInventPosition = _updDocumentBuilder.CreateInventPosition(order, orderItem);

				if(orderItem.ActualSum <= 0
					&& documentEdoTask.DocumentType == EdoDocumentType.UPD)
				{
					if(orderItem.Nomenclature.IsAccountableInTrueMark && unprocessedCodes.Any())
					{
						var i = 0;
						
						while(i < unprocessedCodes.Count)
						{
							if(unprocessedCodes[i].ProductCode.SourceCode != null
								&& unprocessedCodes[i].ProductCode.ResultCode is null
								&& orderItem.Nomenclature.Gtins.Any(x => x.GtinNumber == unprocessedCodes[i].ProductCode.SourceCode.Gtin))
							{
								_trueMarkCodesPool.PutCode(unprocessedCodes[i].ProductCode.SourceCode.Id);
								documentEdoTask.Items.Remove(unprocessedCodes[i]);
								unprocessedCodes.RemoveAt(i);
							}
							else
							{
								i++;
							}
						}
					}
					
					continue;
				}

				if(orderItem.Nomenclature.IsAccountableInTrueMark)
				{
					var assignedQuantity = 0;
					while(assignedQuantity < orderItem.CurrentCount)
					{
						var availableQuantity = orderItem.CurrentCount - assignedQuantity;

						var availableGroupGtins = orderItem.Nomenclature.GroupGtins
							.Where(x => x.CodesCount <= availableQuantity)
							.OrderByDescending(x => x.CodesCount);

						TrueMarkGroupCode groupCode = null;
						foreach(var availableGtin in availableGroupGtins)
						{
							groupCode = groupCodesWithTaskItems.Keys.FirstOrDefault(x => x.GTIN == availableGtin.GtinNumber);
							if(groupCode == null)
							{
								continue;
							}

							// установка в ResultCode всем ProductCode в группе
							var groupTaskItems = groupCodesWithTaskItems[groupCode];
							foreach(var groupTaskItem in groupTaskItems)
							{
								groupTaskItem.ProductCode.ResultCode = groupTaskItem.ProductCode.SourceCode;
								groupTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
							}

							groupCodesWithTaskItems.Remove(groupCode);
							break;
						}

						if(groupCode != null)
						{
							var codesInGroup = groupCode
								.GetAllCodes()
								.Count(x => x.IsTrueMarkIdentificationCode);

							var codeItem = new UpdProductCode
							{
								GroupCode = groupCode,
								Quantity = codesInGroup
							};
							codeItemsToAssign.Add(codeItem);
							assignedQuantity += codesInGroup;
							continue;
						}


						// затем, если ничего не смогли взять из групповых, то ищем и назначаем из индивидуальных
						// в которыех есть заполенный SourceCode, т.е. исключаем неотсканированные позиции задачи

						TrueMarkIdentificationCode individualCode = null;
						var availableGtins = orderItem.Nomenclature.Gtins.Select(x => x.GtinNumber);
						foreach(var availableGtin in availableGtins)
						{
							// Бутылку, которая по нашей базе числится в упаковке, не попавшей в документ целиком, и не имеет
							// криптохвоста (код получен из состава упаковки, а не отсканирован), поштучно не берём:
							// у перепродажи связь с упаковкой не снимается, а замены кодом из пула нет.
							var availableCode = unprocessedCodes.FirstOrDefault(x => x.ProductCode.SourceCode.Gtin == availableGtin
								&& (x.ProductCode.SourceCode.ParentGroupCodeId == null
									|| !string.IsNullOrEmpty((x.ProductCode.ResultCode ?? x.ProductCode.SourceCode).CheckCodeValue)));
							if(availableCode == null)
							{
								continue;
							}

							// ResultCode будет заполнен, если проиходит повторное создание документов
							// индивидуальные коды при этом будут обновлены после валидации
							if(availableCode.ProductCode.ResultCode == null)
							{
								availableCode.ProductCode.ResultCode = availableCode.ProductCode.SourceCode;
								availableCode.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
							}

							individualCode = availableCode.ProductCode.ResultCode;
							unprocessedCodes.Remove(availableCode);
							break;
						}

						if(individualCode != null)
						{
							var codeItem = new UpdProductCode
							{
								IndividualCode = individualCode,
								Quantity = 1
							};
							codeItemsToAssign.Add(codeItem);
							assignedQuantity++;
							continue;
						}

						// Недостаточно кодов для назначения для перепродажи
						throw new ResaleMissingCodesOnFillInventPositionsException();
					}
				}

				updInventPosition.Codes = codeItemsToAssign;
				updInventPositions.Add(updInventPosition);
			}

			updDocument.InventPositions = updInventPositions;

			documentEdoTask.Upd = updDocument;

			// Транспортный код, который нельзя указать целиком, - конфликт, только если документ указывает его целиком
			_trueMarkCodeHierarchyService.ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(
				_uow,
				aggregateCodeReconciliations,
				_updTransportCodeService.GetCompleteRootTransportCodeIds(documentEdoTask));
		}

		private void MoveGroupCodesExcludedFromDocumentToIndividualSelection(
			DocumentEdoTask documentEdoTask,
			IReadOnlyList<TrueMarkAggregateCodeReconciliation> aggregateCodeReconciliations,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			List<EdoTaskItem> unprocessedCodes)
		{
			var excludedGroupCodes = aggregateCodeReconciliations
				.Where(x => x.IsExcludedFromDocument && x.Code.IsTrueMarkGroupCode)
				.ToDictionary(x => x.Code.TrueMarkGroupCode.Id);

			var movedGroupCodes = groupCodesWithTaskItems.MoveGroupCodesToIndividualSelection(
				excludedGroupCodes.Keys,
				unprocessedCodes);

			foreach(var groupCode in movedGroupCodes)
			{
				var reconciliation = excludedGroupCodes[groupCode.Id];

				_logger.LogInformation(
					"Агрегатный код {AggregateCode} ({AggregateKind}) не идёт целиком в документ задачи {EdoTaskId} заказа {OrderId}: {Reason}",
					reconciliation.DisplayCode,
					reconciliation.Kind,
					documentEdoTask.Id,
					documentEdoTask.FormalEdoRequest.Order.Id,
					reconciliation.ReasonsToString());
			}
		}

		private async Task MoveGroupCodesInActiveDocumentsToIndividualSelectionAsync(
			DocumentEdoTask documentEdoTask,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			List<EdoTaskItem> unprocessedCodes,
			CancellationToken cancellationToken)
		{
			var groupCodesInActiveDocuments = await _trueMarkCodeRepository.GetGroupCodesInActiveEdoDocumentsAsync(
				groupCodesWithTaskItems.Keys.Select(x => x.Id).ToArray(),
				documentEdoTask.Id,
				cancellationToken);

			var movedGroupCodes = groupCodesWithTaskItems.MoveGroupCodesToIndividualSelection(
				groupCodesInActiveDocuments.Select(x => x.GroupCodeId),
				unprocessedCodes);

			foreach(var groupCode in movedGroupCodes)
			{
				var blockingEdoTaskId = groupCodesInActiveDocuments.First(x => x.GroupCodeId == groupCode.Id).EdoTaskId;

				_logger.LogInformation(
					"Упаковка {AggregateCode} не идёт целиком в документ задачи {EdoTaskId} заказа {OrderId}: "
						+ "указана в действующем документе задачи {BlockingEdoTaskId}",
					groupCode.IdentificationCode,
					documentEdoTask.Id,
					documentEdoTask.FormalEdoRequest.Order.Id,
					blockingEdoTaskId);
			}
		}

		private async Task<IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>>> TakeGroupCodesWithTaskItems(
			List<EdoTaskItem> unprocessedTaskItems,
			CancellationToken cancellationToken
			)
		{
			// нашли все индивидуальные коды, которые содержатся в группах
			// В целую упаковку берутся строки, которые укажут саму бутылку
			var codesThatContainedInGroup = unprocessedTaskItems
				.Where(x => x.ProductCode.SourceCode != null)
				.Where(x => x.ProductCode.SourceCode.IsInvalid == false)
				.Where(x => x.ProductCode.SourceCode.ParentGroupCodeId != null)
				.Where(x => x.ProductCode.ResultCode == null || x.ProductCode.ResultCode.Id == x.ProductCode.SourceCode.Id)
				.ToList()
				;

			// Неполные группы после проверки состава вернутся в индивидуальную обработку.
			unprocessedTaskItems.RemoveAll(x => codesThatContainedInGroup.Contains(x));

			var groupped = codesThatContainedInGroup
				.GroupBy(x => x.ProductCode.SourceCode.ParentGroupCodeId);

			var parentCodesIds = groupped
				.Select(x => x.Key)
				.Distinct();

			var parentCodes = new List<TrueMarkGroupCode>();
			foreach(var parentCodesId in parentCodesIds)
			{
				var parentCode = await _trueMarkCodeRepository.GetGroupCode(parentCodesId.Value, cancellationToken);

				if(parentCode == null)
				{
					continue;
				}

				parentCodes.Add(parentCode);
			}

			var result = new Dictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>>();

			foreach(var parentCode in parentCodes)
			{
				var groupCodeIds = new HashSet<int>(parentCode.GetAllCodes()
					.Where(x => x.IsTrueMarkIdentificationCode)
					.Select(x => x.TrueMarkIdentificationCode.Id));
				var groupItems = codesThatContainedInGroup
					.Where(x => groupCodeIds.Contains(x.ProductCode.SourceCode.Id)).ToList();
				if(!groupCodeIds.SetEquals(groupItems.Select(x => x.ProductCode.SourceCode.Id)))
				{
					unprocessedTaskItems.AddRange(groupItems);
					continue;
				}
				result.Add(parentCode, groupItems);
			}

			// нашли все групповые коды

			return result;
		}

		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
