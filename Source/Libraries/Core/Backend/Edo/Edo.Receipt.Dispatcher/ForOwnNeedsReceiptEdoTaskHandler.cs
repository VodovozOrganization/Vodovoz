using Core.Infrastructure;
using Edo.Admin;
using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using Edo.Problems.Exception.Sources;
using Edo.Problems.Validation;
using MassTransit;
using Microsoft.Extensions.Logging;
using NHibernate;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Codes.Pool;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Extensions;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Domain.Client;
using Vodovoz.Settings.Edo;
using Vodovoz.Settings.Organizations;

namespace Edo.Receipt.Dispatcher
{
	public class ForOwnNeedsReceiptEdoTaskHandler : IDisposable
	{
		private readonly ILogger<ForOwnNeedsReceiptEdoTaskHandler> _logger;
		private readonly EdoTaskItemTrueMarkStatusProviderFactory _edoTaskTrueMarkCodeCheckerFactory;
		private readonly TransferRequestCreator _transferRequestCreator;
		private readonly IEdoRepository _edoRepository;
		private readonly IEdoReceiptSettings _edoReceiptSettings;
		private readonly ITrueMarkCodesValidator _localCodesValidator;
		private readonly ReceiptTrueMarkCodesPool _trueMarkCodesPool;
		private readonly ITrueMarkCodesPoolCodeProvider _trueMarkCodesPoolCodeProvider;
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository;
		private readonly IGenericRepository<TrueMarkProductCode> _productCodeRepository;
		private readonly IGenericRepository<GtinEntity> _gtinRepository;
		private readonly IEdoOrderContactProvider _edoOrderContactProvider;
		private readonly ISaveCodesService _saveCodesService;
		private readonly IOrganizationSettings _organizationSettings;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly EdoCancellationService _edoCancellationService;
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeService;
		private readonly IUnitOfWork _uow;
		private readonly EdoTaskValidator _edoTaskValidator;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly int _maxCodesInReceipt;

		public ForOwnNeedsReceiptEdoTaskHandler(
			ILogger<ForOwnNeedsReceiptEdoTaskHandler> logger,
			IUnitOfWork uow,
			EdoTaskValidator edoTaskValidator,
			EdoProblemRegistrar edoProblemRegistrar,
			EdoTaskItemTrueMarkStatusProviderFactory edoTaskTrueMarkCodeCheckerFactory,
			TransferRequestCreator transferRequestCreator,
			IEdoRepository edoRepository,
			IEdoReceiptSettings edoReceiptSettings,
			ITrueMarkCodesValidator localCodesValidator,
			ReceiptTrueMarkCodesPool trueMarkCodesPool,
			ITrueMarkCodesPoolCodeProvider trueMarkCodesPoolCodeProvider,
			ITrueMarkCodeRepository trueMarkCodeRepository,
			IGenericRepository<TrueMarkProductCode> productCodeRepository,
			IGenericRepository<GtinEntity> gtinRepository,
			IEdoOrderContactProvider edoOrderContactProvider,
			ISaveCodesService saveCodesService,
			IOrganizationSettings organizationSettings,
			IPublishEndpoint publishEndpoint,
			EdoCancellationService edoCancellationService,
			ITrueMarkCodeHierarchyService trueMarkCodeService)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_edoTaskValidator = edoTaskValidator ?? throw new ArgumentNullException(nameof(edoTaskValidator));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_edoTaskTrueMarkCodeCheckerFactory = edoTaskTrueMarkCodeCheckerFactory ?? throw new ArgumentNullException(nameof(edoTaskTrueMarkCodeCheckerFactory));
			_transferRequestCreator = transferRequestCreator ?? throw new ArgumentNullException(nameof(transferRequestCreator));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
			_edoReceiptSettings = edoReceiptSettings ?? throw new ArgumentNullException(nameof(edoReceiptSettings));
			_localCodesValidator = localCodesValidator ?? throw new ArgumentNullException(nameof(localCodesValidator));
			_trueMarkCodesPool = trueMarkCodesPool ?? throw new ArgumentNullException(nameof(trueMarkCodesPool));
			_trueMarkCodesPoolCodeProvider = trueMarkCodesPoolCodeProvider ?? throw new ArgumentNullException(nameof(trueMarkCodesPoolCodeProvider));
			_productCodeRepository = productCodeRepository ?? throw new ArgumentNullException(nameof(productCodeRepository));
			_gtinRepository = gtinRepository ?? throw new ArgumentNullException(nameof(gtinRepository));
			_edoOrderContactProvider = edoOrderContactProvider ?? throw new ArgumentNullException(nameof(edoOrderContactProvider));
			_saveCodesService = saveCodesService ?? throw new ArgumentNullException(nameof(saveCodesService));
			_organizationSettings = organizationSettings ?? throw new ArgumentNullException(nameof(organizationSettings));
			_trueMarkCodeRepository = trueMarkCodeRepository ?? throw new ArgumentNullException(nameof(trueMarkCodeRepository));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_edoCancellationService = edoCancellationService ?? throw new ArgumentNullException(nameof(edoCancellationService));
			_maxCodesInReceipt = _edoReceiptSettings.MaxCodesInReceiptCount;
			_trueMarkCodeService = trueMarkCodeService ?? throw new ArgumentNullException(nameof(trueMarkCodeService));
		}

		public async Task HandleNewReceipt(ReceiptEdoTask receiptEdoTask, CancellationToken cancellationToken)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;
			if(order.Client.ReasonForLeaving == ReasonForLeaving.Resale)
			{
				throw new InvalidOperationException($"Попытка обработать чек с причиной выбытия " +
					$"{order.Client.ReasonForLeaving} обработчиком для {ReasonForLeaving.ForOwnNeeds}.");
			}

			// предзагрузка для ускорения
			var productCodes = await _uow.Session.QueryOver<TrueMarkProductCode>()
				.Fetch(SelectMode.Fetch, x => x.SourceCode)
				.Fetch(SelectMode.Fetch, x => x.ResultCode)
				.Where(x => x.CustomerEdoRequest.Id == receiptEdoTask.FormalEdoRequest.Id)
				.ListAsync();

			var taskCodes = await _uow.Session.QueryOver<EdoTaskItem>()
				.Fetch(SelectMode.Fetch, x => x.ProductCode)
				.Fetch(SelectMode.Fetch, x => x.ProductCode.SourceCode)
				.Fetch(SelectMode.Fetch, x => x.ProductCode.ResultCode)
				.Where(x => x.CustomerEdoTask.Id == receiptEdoTask.Id)
				.ListAsync(cancellationToken);

			var totalProductCodes = productCodes
				.Union(taskCodes.Select(x => x.ProductCode));

			var sourceCodes = totalProductCodes
				.Where(x => x.SourceCode != null)
				.Select(x => x.SourceCode);

			var resultCodes = totalProductCodes
				.Where(x => x.ResultCode != null)
				.Select(x => x.ResultCode);

			var codesToPreload = sourceCodes.Union(resultCodes).Distinct();
			await _trueMarkCodeRepository.PreloadCodes(codesToPreload, cancellationToken);

			if(productCodes.Any(x => x.SourceCodeStatus == SourceProductCodeStatus.Rejected))
			{
				_logger.LogInformation("Задача Id {EdoTaskId} имеет отклоненные коды, " +
					"значит отправка будет производиться другой задачей", receiptEdoTask.Id);
				return;
			}

			var trueMarkCodesChecker = _edoTaskTrueMarkCodeCheckerFactory.Create(receiptEdoTask);
			
			if(_edoCancellationService.IsEdoTaskMustBeCancelled(receiptEdoTask))
			{
				var reason = "Проблема с составом заказа. Сумма заказа или одна из позиций заказа меньше нуля";

				await _edoCancellationService.CancelTask(receiptEdoTask.Id, reason, false, cancellationToken);
				return;
			}

			var isValid = await _edoTaskValidator.Validate(receiptEdoTask, cancellationToken, trueMarkCodesChecker);
			if(!isValid)
			{
				return;
			}

			// Для уже подготовленного чека повторяем подбор кодов, не меняя принятое решение об отправке на сохранение в пул.
			if(receiptEdoTask.FiscalDocuments.Any())
			{
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			// принудительная отправка чека
			var hasManualSend = receiptEdoTask.FormalEdoRequest.Source == EdoRequestSource.Manual;
			if(hasManualSend)
			{
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			// всегда отправлять чек клиенту
			var hasAlwaysSend = receiptEdoTask.FormalEdoRequest.Order.Client.AlwaysSendReceipts;
			if(hasAlwaysSend)
			{
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			// проверка на наличие чека на сумму за сегодня
			var hasReceiptOnSumToday = await HasReceiptOnSumToday(receiptEdoTask, cancellationToken);
			if(!hasReceiptOnSumToday)
			{
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			// сохранение кодов в пул
			// смена статуса задачи на завершен
			// сохранение задачи
			await SaveCodesToPool(receiptEdoTask, cancellationToken);
			receiptEdoTask.Status = EdoTaskStatus.Completed;
			receiptEdoTask.ReceiptStatus = EdoReceiptStatus.SavedToPool;
			receiptEdoTask.EndTime = DateTime.Now;
			await _uow.SaveAsync(receiptEdoTask, cancellationToken: cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		public async Task HandleTransferComplete(ReceiptEdoTask receiptEdoTask, CancellationToken cancellationToken)
		{
			// Повторный подбор допустим только до отправки любого из фискальных документов.
			if(receiptEdoTask.ReceiptStatus != EdoReceiptStatus.Transfering
				|| receiptEdoTask.Status == EdoTaskStatus.Completed
				|| receiptEdoTask.Status == EdoTaskStatus.Cancelled
				|| receiptEdoTask.Status == EdoTaskStatus.InCancellation
				|| receiptEdoTask.FiscalDocuments.Any(x => x.Stage != FiscalDocumentStage.Preparing))
			{
				return;
			}

			// предзагрузка для ускорения
			var productCodes = await _uow.Session.QueryOver<TrueMarkProductCode>()
				.Fetch(SelectMode.Fetch, x => x.SourceCode)
				.Fetch(SelectMode.Fetch, x => x.ResultCode)
				.Where(x => x.CustomerEdoRequest.Id == receiptEdoTask.FormalEdoRequest.Id)
				.ListAsync();

			var taskCodes = await _uow.Session.QueryOver<EdoTaskItem>()
				.Fetch(SelectMode.Fetch, x => x.ProductCode)
				.Fetch(SelectMode.Fetch, x => x.ProductCode.SourceCode)
				.Fetch(SelectMode.Fetch, x => x.ProductCode.ResultCode)
				.Where(x => x.CustomerEdoTask.Id == receiptEdoTask.Id)
				.ListAsync(cancellationToken);

			var totalProductCodes = productCodes
				.Union(taskCodes.Select(x => x.ProductCode));

			var sourceCodes = totalProductCodes
				.Where(x => x.SourceCode != null)
				.Select(x => x.SourceCode);

			var resultCodes = totalProductCodes
				.Where(x => x.ResultCode != null)
				.Select(x => x.ResultCode);

			var codesToPreload = sourceCodes.Union(resultCodes).Distinct();
			await _trueMarkCodeRepository.PreloadCodes(codesToPreload, cancellationToken);

			if(productCodes.Any(x => x.SourceCodeStatus == SourceProductCodeStatus.Rejected))
			{
				_logger.LogInformation("Задача Id {EdoTaskId} имеет отклоненные коды, " +
					"значит отправка будет производиться другой задачей", receiptEdoTask.Id);
				return;
			}

			var trueMarkCodesChecker = _edoTaskTrueMarkCodeCheckerFactory.Create(receiptEdoTask);

			if(!receiptEdoTask.FiscalDocuments.Any())
			{
				_logger.LogWarning("Отсутствуют фискальные документы. Задача id {edoTaskId} " +
					"отправлена на переобработку.", receiptEdoTask.Id);
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			var markedInventPositions = receiptEdoTask.FiscalDocuments.SelectMany(x => x.InventPositions)
				.Where(x => x.EdoTaskItem != null || x.GroupCode != null);

			var groupedByCode = markedInventPositions.GroupBy(x =>
			{
				if(x.EdoTaskItem != null)
				{
					return x.EdoTaskItem.ProductCode.ResultCode.CashReceiptCode;
				}

				return x.GroupCode.CashReceiptCode;
			});

			var hasDuplicateInventPositions = groupedByCode.Any(x => x.Count() > 1);

			if(hasDuplicateInventPositions)
			{
				_logger.LogWarning("Обнаружено дублирование строк фискальных документов. Задача id {edoTaskId} " +
					"отправлена на переобработку.", receiptEdoTask.Id);

				await _edoProblemRegistrar.OptionalRegisterCustomProblem<FiscalInventPositionDuplicatesDetected>(
					receiptEdoTask, 
					cancellationToken,
					solved: true
				);
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			var taskValidationResult = await _localCodesValidator.ValidateAsync(
					receiptEdoTask,
					trueMarkCodesChecker,
					cancellationToken
				);

			if(!taskValidationResult.IsAllValid && receiptEdoTask.ReceiptStatus == EdoReceiptStatus.New)
			{
				await _uow.SaveAsync(receiptEdoTask, cancellationToken: cancellationToken);
				await _publishEndpoint.Publish(new ReceiptTaskCreatedEvent { ReceiptEdoTaskId = receiptEdoTask.Id }, cancellationToken);
				await _uow.CommitAsync(cancellationToken);
				return;
			}

			if(!taskValidationResult.ReadyToSell)
			{
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, cancellationToken);
				return;
			}

			var groupCodeReconciliations = await _trueMarkCodeService.ReconcileGroupCodesAsync(
				receiptEdoTask.GetFiscalDocumentsGroupCodes(),
				trueMarkCodesChecker,
				cancellationToken);

			if(groupCodeReconciliations.Any(x => !x.CanBeSpecifiedWholeWithoutLinkChanges))
			{
				_logger.LogInformation(
					"Упаковки чека расходятся с ЧЗ. Задача {EdoTaskId} отправлена на переобработку",
					receiptEdoTask.Id);
				await PrepareReceipt(receiptEdoTask, trueMarkCodesChecker, groupCodeReconciliations, cancellationToken);
				return;
			}

			receiptEdoTask.Status = EdoTaskStatus.InProgress;
			receiptEdoTask.ReceiptStatus = EdoReceiptStatus.Sending;
			receiptEdoTask.StartTime = DateTime.Now;
			receiptEdoTask.CashboxId = receiptEdoTask.FormalEdoRequest.Order.Contract.Organization.CashBoxId;
			SolveMissingCodeInPoolProblem(receiptEdoTask);
			await _uow.SaveAsync(receiptEdoTask, cancellationToken: cancellationToken);

			var sendReceiptMessage = new ReceiptReadyToSendEvent { ReceiptEdoTaskId = receiptEdoTask.Id };
			await _publishEndpoint.Publish(sendReceiptMessage);
			await _uow.CommitAsync(cancellationToken);
		}


		private async Task SaveCodesToPool(ReceiptEdoTask receiptEdoTask, CancellationToken cancellationToken)
		{
			await _saveCodesService.SaveCodesToPool(receiptEdoTask, cancellationToken);
		}

		private Task PrepareReceipt(
			ReceiptEdoTask receiptEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken) =>
			PrepareReceipt(
				receiptEdoTask,
				trueMarkCodesChecker,
				Array.Empty<TrueMarkAggregateCodeReconciliation>(),
				cancellationToken);

		private async Task PrepareReceipt(
			ReceiptEdoTask receiptEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			IReadOnlyCollection<TrueMarkAggregateCodeReconciliation> receivedGroupCodeReconciliations,
			CancellationToken cancellationToken)
		{
			var isAfterTransfer = receiptEdoTask.ReceiptStatus == EdoReceiptStatus.Transfering;

			// Внутренние попытки подбора выполняются на стадии распределения, а не проверки после трансфера.
			receiptEdoTask.ReceiptStatus = EdoReceiptStatus.New;

			// Упаковки сверяются до распределения кодов: коды подбираются по уже исправленным связям
			var notWholeGroupCodeIds = await ReconcileGroupCodesAsync(
				receiptEdoTask,
				trueMarkCodesChecker,
				receivedGroupCodeReconciliations,
				cancellationToken);
			await PrepareFiscalDocuments(receiptEdoTask, notWholeGroupCodeIds, cancellationToken);

			// После переноса и при повторном подборе статусы кодов запрашиваются заново
			if(isAfterTransfer)
			{
				trueMarkCodesChecker.ClearCache();
			}
			else
			{
				trueMarkCodesChecker.RefreshCodes();
			}

			TrueMarkTaskValidationResult taskValidationResult;
			bool isValid = true;
			int attempts = 5;

			do
			{
				if(!isValid)
				{
					attempts--;
					await PrepareFiscalDocuments(receiptEdoTask, notWholeGroupCodeIds, cancellationToken);
					trueMarkCodesChecker.ClearCache();
				}

				// проверяем все коды по задаче в ЧЗ
				taskValidationResult = await _localCodesValidator.ValidateAsync(
					receiptEdoTask, 
					trueMarkCodesChecker, 
					cancellationToken
				);
				isValid = taskValidationResult.IsAllValid;
				if(!isValid)
				{
					var wholeGroupCodeIds = new HashSet<int>(receiptEdoTask.GetFiscalDocumentsGroupCodes().Select(x => x.Id));

					// очистка result кодов не валидных позиций
					foreach(var codeResult in taskValidationResult.CodeResults)
					{
						if(codeResult.IsValid)
						{
							continue;
						}

						if(codeResult.EdoTaskItem.ProductCode.ResultCode == null)
						{
							continue;
						}

						// определить что TaskItem принадлежит групповому коду, указанному в чеке целиком
						var parentGroupCodeId = codeResult.EdoTaskItem.ProductCode.ResultCode.ParentGroupCodeId;
						if(parentGroupCodeId != null && wholeGroupCodeIds.Contains(parentGroupCodeId.Value))
						{
							// так же надо зачистить все части этого группового кода
							var groupCode = await _trueMarkCodeRepository.GetGroupCode(
								codeResult.EdoTaskItem.ProductCode.ResultCode.ParentGroupCodeId.Value,
								cancellationToken
							);
							foreach(var individualCode in groupCode.GetAllCodes().Where(x => x.IsTrueMarkIdentificationCode))
							{
								var foundInvalidGroupIdentificationCode = receiptEdoTask.Items
									.FirstOrDefault(x => x.ProductCode.SourceCode == individualCode.TrueMarkIdentificationCode);

								if(foundInvalidGroupIdentificationCode == null)
								{
									continue;
								}

								foundInvalidGroupIdentificationCode.ProductCode.SourceCode = null;
								foundInvalidGroupIdentificationCode.ProductCode.ResultCode = null;
							}
						}
						else
						{
							var gtinNumber = codeResult.EdoTaskItem.ProductCode.ResultCode.Gtin;
							var gtin = _gtinRepository.GetFirstOrDefault(_uow, x => x.GtinNumber == gtinNumber);

							var newCode = await LoadCodeFromPool(
								gtin,
								GetOrderOrganizationInn(receiptEdoTask),
								cancellationToken);
							codeResult.EdoTaskItem.ProductCode.ResultCode = newCode;
							codeResult.EdoTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;

							await _trueMarkCodeService.DisaggregateRelatedCodesAsync(_uow, newCode, cancellationToken);
						}
					}

					continue;
				}

				if(!taskValidationResult.ReadyToSell)
				{
					// Связи снимаются по итоговому составу чека до трансфера: трансфер берёт упаковку и паллету по связям в нашей базе
					await UnlinkReceiptCodesParentsAsync(receiptEdoTask, cancellationToken);

					// создание заявок на трансфер
					var iteration = await _transferRequestCreator.CreateTransferRequests(
						_uow, 
						receiptEdoTask, 
						trueMarkCodesChecker, 
						cancellationToken
					);

					receiptEdoTask.ReceiptStatus = EdoReceiptStatus.Transfering;
					SolveMissingCodeInPoolProblem(receiptEdoTask);
					
					TryRecalculateOrderVat(receiptEdoTask);

					await _uow.SaveAsync(receiptEdoTask, cancellationToken: cancellationToken);

					var receiptTransferMessage = new TransferRequestCreatedEvent { TransferIterationId = iteration.Id };
					await _publishEndpoint.Publish(receiptTransferMessage);
					await _uow.CommitAsync(cancellationToken);
					return;
				}


				if(attempts == 0)
				{
					await _edoProblemRegistrar.RegisterCustomProblem<ReceiptPrepareMaxAttemptsReached>(
						receiptEdoTask, 
						cancellationToken);
					return;
				}

			} while(!isValid && attempts > 0);

			if(!isValid)
			{
				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptPrepareMaxAttemptsReached>(
						receiptEdoTask,
						cancellationToken);
				return;
			}

			if(!receiptEdoTask.FiscalDocuments.Any())
			{
				throw new InvalidOperationException("Проблема с подготовкой фискальных документов. Не удалось создать ни один документ.");
			}

			// Связи снимаются по итоговому составу чека: проданные коды в ЧЗ расформировывают своих родителей
			await UnlinkReceiptCodesParentsAsync(receiptEdoTask, cancellationToken);

			// перевод в отправку
			receiptEdoTask.Status = EdoTaskStatus.InProgress;
			receiptEdoTask.ReceiptStatus = EdoReceiptStatus.Sending;
			receiptEdoTask.StartTime = DateTime.Now;
			receiptEdoTask.CashboxId = receiptEdoTask.FormalEdoRequest.Order.Contract.Organization.CashBoxId;
			SolveMissingCodeInPoolProblem(receiptEdoTask);
			
			TryRecalculateOrderVat(receiptEdoTask);
			
			await _uow.SaveAsync(receiptEdoTask, cancellationToken: cancellationToken);

			var sendReceiptMessage = new ReceiptReadyToSendEvent { ReceiptEdoTaskId = receiptEdoTask.Id };
			await _publishEndpoint.Publish(sendReceiptMessage);
			await _uow.CommitAsync(cancellationToken);
		}

		/// <summary>
		/// Закрывает проблему нехватки кодов в пуле, когда все коды чека подобраны. <br/>
		/// Сохраняется вместе с задачей: при откате обработки проблема остаётся активной
		/// </summary>
		private void SolveMissingCodeInPoolProblem(ReceiptEdoTask receiptEdoTask)
		{
			_edoProblemRegistrar.SolveExceptionProblem<MissingCodeInPool>(receiptEdoTask);

			if(receiptEdoTask.Status == EdoTaskStatus.Problem
				&& receiptEdoTask.Problems.All(x => x.State == TaskProblemState.Solved))
			{
				receiptEdoTask.Status = EdoTaskStatus.InProgress;
			}
		}

		/// <summary>
		/// Расформировывает в нашей базе родителей итоговых кодов чека
		/// </summary>
		private Task UnlinkReceiptCodesParentsAsync(ReceiptEdoTask receiptEdoTask, CancellationToken cancellationToken) =>
			_trueMarkCodeService.UnlinkParentAggregateCodesAsync(
				_uow,
				receiptEdoTask.Id,
				receiptEdoTask.GetFiscalDocumentsGroupCodes(),
				receiptEdoTask.GetFiscalDocumentsIndividualCodes(),
				cancellationToken);

		/// <summary>
		/// Сверяет с ЧЗ упаковки отсканированных кодов задачи и приводит к ней нашу базу
		/// </summary>
		/// <returns>Id упаковок, которые нельзя указать в чеке целиком</returns>
		private async Task<IReadOnlyCollection<int>> ReconcileGroupCodesAsync(
			ReceiptEdoTask receiptEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			IReadOnlyCollection<TrueMarkAggregateCodeReconciliation> receivedReconciliations,
			CancellationToken cancellationToken)
		{
			// Паллеты в чек не идут, поэтому не сверяются
			var groupCodes = await GetParentGroupCodesAsync(
				receiptEdoTask.Items.Select(x => x.ProductCode.SourceCode).Where(x => x != null),
				cancellationToken);

			var reconciliations = await ReconcileMissingGroupCodesAsync(
				groupCodes,
				receivedReconciliations,
				trueMarkCodesChecker,
				cancellationToken);

			if(!reconciliations.Any())
			{
				return Array.Empty<int>();
			}

			var applyResult = await _trueMarkCodeService.ApplyAggregateCodesReconciliationAsync(
				_uow,
				reconciliations,
				receiptEdoTask.Id,
				receiptEdoTask.FormalEdoRequest.Order.Id,
				cancellationToken);

			return applyResult.NotWholeGroupCodeIds;
		}

		/// <summary>
		/// Результаты сверки упаковок: уже полученные используются повторно, по остальным упаковкам запрашивается ЧЗ
		/// </summary>
		private async Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileMissingGroupCodesAsync(
			IReadOnlyCollection<TrueMarkGroupCode> groupCodes,
			IReadOnlyCollection<TrueMarkAggregateCodeReconciliation> receivedReconciliations,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken)
		{
			var receivedByGroupCodeId = receivedReconciliations.ToDictionary(x => x.Code.TrueMarkGroupCode.Id);

			var missingReconciliations = await _trueMarkCodeService.ReconcileGroupCodesAsync(
				groupCodes.Where(x => !receivedByGroupCodeId.ContainsKey(x.Id)),
				trueMarkCodesChecker,
				cancellationToken);

			return groupCodes
				.Where(x => receivedByGroupCodeId.ContainsKey(x.Id))
				.Select(x => receivedByGroupCodeId[x.Id])
				.Concat(missingReconciliations)
				.ToList();
		}

		/// <summary>
		/// Создает фискальные документы
		/// Подготавливает коды
		/// </summary>
		/// <param name="receiptEdoTask"></param>
		/// <param name="notWholeGroupCodeIds">Id упаковок, которые нельзя указать в чеке целиком</param>
		/// <param name="cancellationToken"></param>
		/// <returns></returns>
		private async Task PrepareFiscalDocuments(
			ReceiptEdoTask receiptEdoTask,
			IReadOnlyCollection<int> notWholeGroupCodeIds,
			CancellationToken cancellationToken)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;

			await ResetTaskCodesUsedInOtherOrdersAsync(receiptEdoTask, cancellationToken);

			//получаем продуктовые коды, но только те, в которые не входят консолидированные идентификационные коды
			var receiptEdoTaskProductCodesWithoutConsolidated = GetProductCodesWithoutConsolidatedIdentificationCodes(receiptEdoTask.Items);

			//проверяем продуктовые коды на дубликаты, если дубли найдены, то меняем статус, проблему и устанавливаем кол-во дублей
			CheckProductCodesForDuplicatesAndUpdateIfNeed(receiptEdoTaskProductCodesWithoutConsolidated);

			//создать или обновить немаркированные позиции
			var mainFiscalDocument = UpdateUnmarkedFiscalDocument(receiptEdoTask);
			await UpdateMarkedFiscalDocuments(receiptEdoTask, mainFiscalDocument, notWholeGroupCodeIds, cancellationToken);

			//создать или обновить сумму в чеках
			foreach(var fiscalDocument in receiptEdoTask.FiscalDocuments)
			{
				UpdateReceiptMoneyPositions(fiscalDocument);
			}
		}

		public List<TrueMarkProductCode> GetProductCodesWithoutConsolidatedIdentificationCodes(IEnumerable<EdoTaskItem> edoTaskItems)
		{
			return edoTaskItems
				.Select(x => x.ProductCode)
				.Where(x => x.ResultCode == null)
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentGroupCodeId == null)
				.ToList();
		}

		public void CheckProductCodesForDuplicatesAndUpdateIfNeed(IEnumerable<TrueMarkProductCode> productCodes)
		{
			var sourceAndResultCodesIds = productCodes.Select(x => x.SourceCode.Id)
				.Concat(productCodes.Where(x => x.ResultCode != null).Select(x => x.ResultCode.Id))
				.Distinct()
				.ToList();

			var existingProductCodesByIds = GetProductCodesHavingRequiredResultCodeIds(sourceAndResultCodesIds);

			foreach(var productCode in productCodes)
			{
				if(productCode.ResultCode != null)
				{
					existingProductCodesByIds.TryGetValue(productCode.ResultCode.Id, out var productCodesByResultCodeId);

					if(productCodesByResultCodeId?.Any(x => x.Id != productCode.Id) != true)
					{
						continue;
					}

					productCode.ResultCode = null;
				}

				existingProductCodesByIds.TryGetValue(productCode.SourceCode.Id, out var productCodesBySourceCodeId);

				var duplicatesCount = productCodesBySourceCodeId?.Count(x => x.Id != productCode.Id) ?? 0;

				if(duplicatesCount > 0)
				{
					productCode.SourceCodeStatus = SourceProductCodeStatus.Problem;
					productCode.Problem = ProductCodeProblem.Duplicate;
					productCode.DuplicatesCount = duplicatesCount;
				}
			}
		}

		private IDictionary<int, List<TrueMarkProductCode>> GetProductCodesHavingRequiredResultCodeIds(IEnumerable<int> resultCodeIds)
		{
			return _productCodeRepository
				.Get(_uow, x => resultCodeIds.Contains(x.ResultCode.Id))
				.GroupBy(x => x.ResultCode.Id)
				.ToDictionary(x => x.Key, x => x.ToList());
		}

		public EdoFiscalDocument UpdateUnmarkedFiscalDocument(ReceiptEdoTask receiptEdoTask)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;
			var pricedOrderItems = order.OrderItems
				.Where(x => x.Price != 0m)
				.Where(x => x.Count > 0m)
				.Where(x => x.Sum > 0m);
			var unmarkedOrderItems = pricedOrderItems
				.Where(x => x.Nomenclature.IsAccountableInTrueMark == false);

			var fiscalDocument = PrepareFiscalDocument(receiptEdoTask, 0);

			fiscalDocument.InventPositions.Clear();
			fiscalDocument.MoneyPositions.Clear();

			//обновление не маркированных позиций
			foreach(var unmarkedOrderItem in unmarkedOrderItems)
			{
				var inventPosition = CreateInventPosition(unmarkedOrderItem);
				inventPosition.Quantity = unmarkedOrderItem.Count;
				inventPosition.DiscountSum = unmarkedOrderItem.GetDiscountMoneyWithBonuses(unmarkedOrderItem.Count);

				fiscalDocument.InventPositions.Add(inventPosition);
			}

			return fiscalDocument;
		}

		public async Task UpdateMarkedFiscalDocuments(
			ReceiptEdoTask receiptEdoTask, 
			EdoFiscalDocument mainFiscalDocument, 
			IReadOnlyCollection<int> notWholeGroupCodeIds,
			CancellationToken cancellationToken
			)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;
			var markedOrderItems = order.OrderItems
				.Where(x => x.Price != 0m)
				.Where(x => x.Count > 0m)
				.Where(x => x.Sum > 0m)
				.Where(x => x.Nomenclature.IsAccountableInTrueMark == true);

			var expandedMarkedItems = ExpandMarkedOrderItems(markedOrderItems);
			var unprocessedCodes = receiptEdoTask.Items.ToList();


			// ОБРАБОТКА ГРУППОВЫХ КОДОВ

			// отобрали от списка необработанных кодов все групповые коды
			// их обработаем в первую очередь
			var groupCodesWithTaskItems = await TakeGroupCodesWithTaskItems(unprocessedCodes, cancellationToken);
			await groupCodesWithTaskItems.MoveGroupCodesInActiveDocumentsToIndividualSelectionAsync(
				receiptEdoTask,
				unprocessedCodes,
				_trueMarkCodeRepository,
				_logger,
				cancellationToken);
			var groupCodesWithBottlesInOtherOrders = await FindAndMoveGroupCodesWithBottlesInOtherOrdersAsync(
				receiptEdoTask,
				groupCodesWithTaskItems,
				unprocessedCodes,
				cancellationToken);
			groupCodesWithTaskItems.MoveGroupCodesToIndividualSelection(notWholeGroupCodeIds, unprocessedCodes);

			// Бутылки упаковки без кода проверки доступны своими кодами, поэтому в недоступные не попадают
			MoveGroupCodesWithoutCheckCodeToIndividualSelection(receiptEdoTask, groupCodesWithTaskItems, unprocessedCodes);

			// Множество собирается до подбора: при подборе связи кодов меняются
			var groupCodeIdsInActiveDocuments = await GetSourceCodesGroupCodeIdsInActiveDocumentsAsync(receiptEdoTask, cancellationToken);
			var sourceCodeIdsWithUnavailableOwnCodes = GetSourceCodeIdsWithUnavailableOwnCodes(
				receiptEdoTask,
				groupCodeIdsInActiveDocuments,
				notWholeGroupCodeIds,
				groupCodesWithBottlesInOtherOrders);

			var groupFiscalInventPositions = new List<FiscalInventPosition>();

			foreach(var groupCodeWithTaskItems in groupCodesWithTaskItems.ToList())
			{
				var groupCode = groupCodeWithTaskItems.Key;
				var affectedTaskItems = groupCodeWithTaskItems.Value;

				var individualCodesInGroupCount = affectedTaskItems.Count();

				// знаем кол-во кодов в группе
				// теперь нужно создать позицию в чек на соответствующее кол-во

				// найти товары в заказе подходящие по GTIN группового кода
				var availableOrderItems = expandedMarkedItems
					.Where(x => x.OrderItem.Nomenclature.GroupGtins.Any(g => g.GtinNumber == groupCode.GTIN));

				// группируем распределнные товары заказа обратно по одному orderItem
				// чтобы мы могли назначить групповой код на определенный orderItem, в котором 
				// имеется достаточное кол-во товаров для группового кода
				var groupedByOrderItem = availableOrderItems.GroupBy(x => x.OrderItem.Id);

				foreach(var expandedOrderItemsForOrderItem in groupedByOrderItem)
				{
					var orderItem = expandedOrderItemsForOrderItem.First().OrderItem;

					var expandedOrderItemsForOrderItemList = expandedOrderItemsForOrderItem.ToList();
					var orderItemsCount = expandedOrderItemsForOrderItemList.Count;

					if(orderItemsCount < individualCodesInGroupCount)
					{
						// если кол-во товаров в OrderItem меньше чем кодов в группе, то
						// продолжаем искать другие OrderItem, где будет достаточное кол-во товаров
						continue;
					}

					// проверяем, что стоимость за единицу товара для группового кода можно
					// получить без остатка (до копеек). Если нет, то не объединяем строки заказа под
					// групповой код на этом OrderItem, продолжаем искать другой подходящий OrderItem
					var pricePerItemForGroupCode = Math.Round(orderItem.Price, 2);
					var groupCodeNetSum =
						pricePerItemForGroupCode * individualCodesInGroupCount
						- expandedOrderItemsForOrderItemList
							.Take(individualCodesInGroupCount)
							.Sum(x => x.DiscountPerSingleItem);

					if(!CanSplitGroupEvenly(groupCodeNetSum, individualCodesInGroupCount))
					{
						continue;
					}

					var inventPosition = CreateInventPosition(orderItem);

					// i использовать не надо, цикл нужен только для того чтобы прибавить позиции
					// нужное кол-во раз, соответствующее кол-ву кодов в группе
					for(int i = 0; i < individualCodesInGroupCount; i++)
					{
						var firstAvailableExpandedOrderItem = expandedOrderItemsForOrderItemList.First();

						// делаем инкремент потомучто expandedOrderItem соответствует одной единице товара в OrderItem
						inventPosition.Quantity++;
						// добавляем пропроциональную скидку для одной еденицы товара, которая была ранее рассчитана
						// при распределении товаров заказа на их кол-во в каждом товаре
						inventPosition.DiscountSum += firstAvailableExpandedOrderItem.DiscountPerSingleItem;


						// исключаем обработанный товар из первоначального списка распределенных товаров
						// чтобы при обработке следующей группы, этот товар не попал под обработку, потому
						// что мы его уже назначили на определенную группу и забрали от него сумму пропорциональной скидки
						expandedMarkedItems.Remove(firstAvailableExpandedOrderItem);

						// исключаем обработанный товар из списка распределенных товаров на текущем OrderItem, для того
						// чтобы на следующей итерации цикла for мы не обработали его еще раз
						expandedOrderItemsForOrderItemList.Remove(firstAvailableExpandedOrderItem);
					}

					inventPosition.EdoTaskItem = null;
					inventPosition.GroupCode = groupCode;
					AcceptSourceCodes(affectedTaskItems);

					groupFiscalInventPositions.Add(inventPosition);

					// убираем назначенный групповой код из списка, чтобы потом увидеть не назначенные остатки
					// и обработать их отдельно, другим способом
					groupCodesWithTaskItems.Remove(groupCode);
					break;
				}
			}

			// оставшиемся группы распределяем на любые товары в заказе 
			// без жесткой привязки к конкретному OrderItem
			// но в InventPosition будет указан только первый OrderItem

			foreach(var remainGroupCodeItem in groupCodesWithTaskItems.ToList())
			{
				var groupCode = remainGroupCodeItem.Key;
				var individualCodesInGroupCount = remainGroupCodeItem.Value.Count();

				// знаем кол-во кодов в группе
				// теперь нужно создать позицию в чек на соответствующее кол-во

				// найти товары в заказе подходящие по GTIN группового кода
				var orderItemsForInventoryPosition = expandedMarkedItems
					.Where(x => x.OrderItem.Nomenclature.GroupGtins.Any(g => g.GtinNumber == groupCode.GTIN))
					.Take(individualCodesInGroupCount)
					.ToList();

				if(orderItemsForInventoryPosition.Count < individualCodesInGroupCount)
				{
					_logger.LogWarning(
						"Для группового кода Id {groupCodeId} GTIN {groupCodeGTIN} не хватает товаров в заказе. Коды упаковки подбираются поштучно",
						groupCode.Id, groupCode.GTIN);

					// Входящие штучные коды возвращаются в необработанные: лишние удалятся из задачи как неиспользованные
					unprocessedCodes.AddRange(remainGroupCodeItem.Value);
					groupCodesWithTaskItems.Remove(groupCode);
					continue;
				}

				var orderItemsForInventoryPositionPricesSum =
					orderItemsForInventoryPosition.Sum(x => x.OrderItem.Price);

				var orderItemsForInventoryPositionDiscountsSum =
					orderItemsForInventoryPosition.Sum(x => x.DiscountPerSingleItem);

				// проверяем, что чистую стоимость за единицу товара для группового кода можно
				// получить без остатка (до копеек). Если нет, то не объединяем строки заказа под
				// групповой код: входящие штучные коды подбираются поштучно, а строки
				// заказа уйдут в индивидуальную обработку с подбором недостающих кодов из пула
				var groupCodeNetSum =
					orderItemsForInventoryPositionPricesSum - orderItemsForInventoryPositionDiscountsSum;

				if(!CanSplitGroupEvenly(groupCodeNetSum, individualCodesInGroupCount))
				{
					// групповой код нельзя использовать в чеке: входящие штучные коды возвращаем
					// в общий список необработанных (эти коды были удалены из unprocessedCodes в методе TakeGroupCodesWithTaskItems)
					// Строки заказа при этом уйдут в индивидуальную обработку с подбором недостающих кодов из пула
					unprocessedCodes.AddRange(remainGroupCodeItem.Value);
					groupCodesWithTaskItems.Remove(groupCode);
					continue;
				}

				//Округляем цену за единицу до копееек в большую стороную. Далее при необходимости увеличим сумму скидки
				var pricePerItem = Math.Ceiling(100 * orderItemsForInventoryPositionPricesSum / individualCodesInGroupCount) / 100;

				var inventPosition = CreateInventPosition(orderItemsForInventoryPosition.Select(x => x.OrderItem), pricePerItem);
				inventPosition.Quantity = orderItemsForInventoryPosition.Count;
				inventPosition.EdoTaskItem = null;
				inventPosition.GroupCode = groupCode;
				inventPosition.DiscountSum =
					orderItemsForInventoryPositionDiscountsSum + (inventPosition.Price * inventPosition.Quantity - orderItemsForInventoryPositionPricesSum);

				AcceptSourceCodes(remainGroupCodeItem.Value);

				groupFiscalInventPositions.Add(inventPosition);

				foreach(var orderItemInInventoyPosition in orderItemsForInventoryPosition)
				{
					// исключаем обработанный товар из первоначального списка распределенных товаров
					// чтобы при обработке следующей группы, этот товар не попал под обработку, потому
					// что мы его уже назначили на определенную группу и забрали от него сумму пропорциональной скидки
					expandedMarkedItems.Remove(orderItemInInventoyPosition);
				}
			}

			// РАСПРЕДЕЛЕНИЕ ГРУППОВЫХ InventPosition НА ФИСКАЛЬНЫЕ ДОКУМЕНТЫ
			var documentIndex = mainFiscalDocument.Index;
			var currentFiscalDocument = mainFiscalDocument;
			var currentProcessingGroupPositions = groupFiscalInventPositions.Skip(0).Take(_maxCodesInReceipt);
			var lastGroupFiscalInventPositionsCount = 0;
			do
			{
				// записываем сколько было добавлено позиций в последнем документе
				// чтобы дополнить документ до максимального кол-ва позиций в обработке индивидуальных кодов
				lastGroupFiscalInventPositionsCount = currentProcessingGroupPositions.Count();
				if(lastGroupFiscalInventPositionsCount == 0)
				{
					break;
				}

				foreach(var processingGroupPosition in currentProcessingGroupPositions)
				{
					currentFiscalDocument.InventPositions.Add(processingGroupPosition);
				}

				currentProcessingGroupPositions = groupFiscalInventPositions
						.Skip(_maxCodesInReceipt * (documentIndex + 1))
						.Take(_maxCodesInReceipt);

				// подготавливаем данные для следующей итерации
				if(currentProcessingGroupPositions.Any())
				{
					documentIndex++;
					currentFiscalDocument = PrepareFiscalDocument(receiptEdoTask, documentIndex);
				}

			} while(currentProcessingGroupPositions.Any());


			// ОБРАБОТКА ИНДИВИДУАЛЬНЫХ КОДОВ

			var processedPositions = expandedMarkedItems.ToList();

			var currentProcessingPositions = processedPositions
				// выбираем то кол-во позиций которое не хватает до максимального
				// кол-ва позиций в текущем фискальном документе
				.Take(_maxCodesInReceipt - lastGroupFiscalInventPositionsCount)
				.ToList();

			do
			{
				if(!currentProcessingPositions.Any())
				{
					break;
				}

				// заполняем товарами с кодами текущий документ
				foreach(var processingPosition in currentProcessingPositions)
				{
					var inventPosition = await PrepareMarkedInventPosition(
						receiptEdoTask,
						processingPosition.OrderItem,
						unprocessedCodes,
						sourceCodeIdsWithUnavailableOwnCodes,
						cancellationToken
					);
					inventPosition.DiscountSum = processingPosition.DiscountPerSingleItem;

					currentFiscalDocument.InventPositions.Add(inventPosition);
					processedPositions.Remove(processingPosition);

				}

				// подготавливаем данные для следующей итерации
				currentProcessingPositions = processedPositions
					.Take(_maxCodesInReceipt)
					.ToList();

				if(currentProcessingPositions.Any())
				{
					documentIndex++;
					currentFiscalDocument = PrepareFiscalDocument(receiptEdoTask, documentIndex);
				}

			} while(currentProcessingPositions.Any());

			// Связи в нашей базе снимаются после распределения кодов по позициям: решения о составе принимаются до изменений иерархии
			await UnlinkGroupCodesWithBottlesInOtherOrdersAsync(receiptEdoTask, groupCodesWithBottlesInOtherOrders, cancellationToken);

			// Очистка неиспользованных элементов: коды, не попавшие ни в одну позицию чека, в чек не идут.
			// Для собственных нужд лишние коды удаляются из задачи, иначе они не дают перевести чек в отправку,
			// а трансфер их не переносит, так как это исходные коды
			foreach(var unprocessedCode in unprocessedCodes)
			{
				if(unprocessedCode.ProductCode.SourceCode != null)
				{
					_logger.LogInformation(
						"Код {IdentificationCode} задачи {EdoTaskId} заказа {OrderId} не подошел ни к одной позиции чека и удаляется из задачи",
						unprocessedCode.ProductCode.SourceCode.IdentificationCode,
						receiptEdoTask.Id,
						order.Id);
				}

				receiptEdoTask.Items.Remove(unprocessedCode);
				await _uow.DeleteAsync(unprocessedCode, cancellationToken);
			}

			await ReturnUnusedCodesToPoolAsync(
				receiptEdoTask,
				unprocessedCodes,
				sourceCodeIdsWithUnavailableOwnCodes,
				cancellationToken);
		}

		/// <summary>
		/// Возвращает в пул отсканированные коды, удалённые из задачи. <br/>
		/// Не возвращаются коды недействительные, с проблемой, заменённые, уже сохранённые в пул
		/// и занятые: в этом чеке, в другой строке кодов товара или в упаковке, которую нельзя указать поштучно. <br/>
		/// Также не возвращаются коды бесплатных товаров заказа: в чек они не идут, но товар передан клиенту
		/// </summary>
		/// <param name="receiptEdoTask">Задача чека, из которой неиспользованные элементы уже удалены</param>
		/// <param name="unusedItems">Элементы, удалённые из задачи</param>
		/// <param name="sourceCodeIdsWithUnavailableOwnCodes">Id исходных кодов, которые нельзя указать своими кодами</param>
		/// <param name="cancellationToken">Токен отмены</param>
		private async Task ReturnUnusedCodesToPoolAsync(
			ReceiptEdoTask receiptEdoTask,
			IEnumerable<EdoTaskItem> unusedItems,
			ISet<int> sourceCodeIdsWithUnavailableOwnCodes,
			CancellationToken cancellationToken)
		{
			var taskCodeIds = new HashSet<int>(receiptEdoTask.Items
				.SelectMany(x => new[] { x.ProductCode.SourceCode, x.ProductCode.ResultCode })
				.Where(x => x != null)
				.Select(x => x.Id));

			var productCodes = unusedItems
				.Select(x => x.ProductCode)
				.Where(x => x.SourceCode != null
					&& !x.SourceCode.IsInvalid
					&& x.Problem == ProductCodeProblem.None
					&& x.SourceCodeStatus.IsIn(SourceProductCodeStatus.New, SourceProductCodeStatus.Accepted)
					&& !taskCodeIds.Contains(x.SourceCode.Id)
					&& !sourceCodeIdsWithUnavailableOwnCodes.Contains(x.SourceCode.Id))
				.ToList();

			ExcludeFreeOrderItemsCodes(receiptEdoTask, productCodes);

			if(!productCodes.Any())
			{
				return;
			}

			var usages = await _trueMarkCodeRepository.GetResultCodeUsagesAsync(
				productCodes.Select(x => x.SourceCode.Id),
				cancellationToken);

			foreach(var productCode in productCodes)
			{
				if(usages.Any(x => x.Code.Id == productCode.SourceCode.Id && x.ProductCodeId != productCode.Id))
				{
					continue;
				}

				await _saveCodesService.SaveCodeToPool(productCode, cancellationToken);

				_logger.LogInformation(
					"Код {IdentificationCode}, удаленный из задачи {EdoTaskId}, возвращен в пул",
					productCode.SourceCode.IdentificationCode,
					receiptEdoTask.Id);
			}
		}

		/// <summary>
		/// Исключает из списка коды бесплатных маркированных товаров заказа, не больше количества этих товаров
		/// </summary>
		/// <param name="receiptEdoTask">Задача чека</param>
		/// <param name="productCodes">Коды, не попавшие в чек</param>
		private void ExcludeFreeOrderItemsCodes(ReceiptEdoTask receiptEdoTask, List<TrueMarkProductCode> productCodes)
		{
			var freeOrderItems = receiptEdoTask.FormalEdoRequest.Order.OrderItems
				.Where(x => x.Nomenclature.IsAccountableInTrueMark)
				.Where(x => x.Price == 0m || x.Sum <= 0m);

			foreach(var freeOrderItem in freeOrderItems)
			{
				var gtins = new HashSet<string>(freeOrderItem.Nomenclature.Gtins.Select(x => x.GtinNumber));

				for(var i = 0; i < freeOrderItem.CurrentCount; i++)
				{
					var freeItemCode = productCodes.FirstOrDefault(x => gtins.Contains(x.SourceCode.Gtin));

					if(freeItemCode == null)
					{
						break;
					}

					productCodes.Remove(freeItemCode);

					_logger.LogInformation(
						"Код {IdentificationCode} бесплатного товара удален из задачи {EdoTaskId} без возврата в пул",
						freeItemCode.SourceCode.IdentificationCode,
						receiptEdoTask.Id);
				}
			}
		}

		/// <summary>
		/// Назначает отсканированные коды итоговыми, если итоговый код ещё не назначен
		/// </summary>
		private static void AcceptSourceCodes(IEnumerable<EdoTaskItem> taskItems)
		{
			foreach(var productCode in taskItems.Select(x => x.ProductCode).Where(x => x.ResultCode == null))
			{
				productCode.ResultCode = productCode.SourceCode;
				productCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
			}
		}

		/// <summary>
		/// Определяет, можно ли получить чистую стоимость за единицу товара для группового кода
		/// без остатка (с точностью до копеек). Если нет, то товары нельзя объединять в одну
		/// строку чека под этот групповой код
		/// </summary>
		/// <param name="netSum">Чистая стоимость строки чека (цена * кол-во - скидка)</param>
		/// <param name="quantity">Количество товаров, покрываемых групповым кодом</param>
		private static bool CanSplitGroupEvenly(decimal netSum, decimal quantity)
		{
			if(quantity <= 0)
			{
				return false;
			}

			return (netSum * 100m) % quantity == 0;
		}

		/// <summary>
		/// Проверка кодов, которые задача укажет, на использование в других заказах.
		/// Код, использованный в другом заказе, сбрасывается, дальше его заменит код из пула
		/// </summary>
		private async Task ResetTaskCodesUsedInOtherOrdersAsync(ReceiptEdoTask receiptEdoTask, CancellationToken cancellationToken)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;

			var codesUsage = await _trueMarkCodeService.GetCodesUsageInOtherOrdersAsync(
				receiptEdoTask.Items.GetCodesToSpecify(),
				order.Id,
				cancellationToken);

			foreach(var usage in receiptEdoTask.Items.ResetCodesUsedInOtherOrders(codesUsage))
			{
				_logger.LogInformation(
					"Код {IdentificationCode} задачи {EdoTaskId} заказа {OrderId} не идёт в документ и заменяется кодом из пула: {Reason}",
					usage.Code.IdentificationCode,
					receiptEdoTask.Id,
					order.Id,
					usage.ToReason());
			}
		}

		/// <summary>
		/// Находит упаковки отсканированных кодов, бутылка которых использована в другом заказе, и переносит их в поштучный подбор
		/// </summary>
		/// <returns>Упаковки, связи которых нужно снять после распределения кодов по позициям</returns>
		private async Task<IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder>>
			FindAndMoveGroupCodesWithBottlesInOtherOrdersAsync(
			ReceiptEdoTask receiptEdoTask,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			List<EdoTaskItem> unprocessedCodes,
			CancellationToken cancellationToken)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;

			// Упаковка могла быть отсканирована не целиком, поэтому проверяются все отсканированные коды
			var aggregateCodesWithBottles = await _trueMarkCodeService.GetAggregateCodesWithBottlesInOtherOrdersAsync(
				_uow,
				receiptEdoTask.Items.Select(x => x.ProductCode.SourceCode),
				order.Id,
				cancellationToken);

			var groupCodesWithBottles = await ExceptGroupCodesInActiveDocumentsAsync(
				receiptEdoTask,
				aggregateCodesWithBottles.Where(x => x.Kind == TrueMarkAggregateCodeKind.Group).ToList(),
				cancellationToken);

			groupCodesWithTaskItems.MoveGroupCodesToIndividualSelection(
				groupCodesWithBottles.Select(x => x.Code.TrueMarkGroupCode.Id),
				unprocessedCodes);

			foreach(var groupCode in groupCodesWithBottles)
			{
				_logger.LogInformation(
					"Упаковка {AggregateCode} не идёт целиком в документ задачи {EdoTaskId} заказа {OrderId}: {Reason}",
					groupCode.DisplayCode,
					receiptEdoTask.Id,
					order.Id,
					groupCode.Usage.ToReason());
			}

			return groupCodesWithBottles;
		}

		/// <summary>
		/// Упаковки, кроме указанных в действующих документах других задач
		/// </summary>
		private async Task<IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder>> ExceptGroupCodesInActiveDocumentsAsync(
			ReceiptEdoTask receiptEdoTask,
			IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder> groupCodes,
			CancellationToken cancellationToken)
		{
			if(!groupCodes.Any())
			{
				return groupCodes;
			}

			var groupCodesInActiveDocuments = await _trueMarkCodeRepository.GetGroupCodesInActiveEdoDocumentsAsync(
				groupCodes.Select(x => x.Code.TrueMarkGroupCode.Id).ToArray(),
				receiptEdoTask.Id,
				cancellationToken);
			var groupCodeIdsInActiveDocuments = new HashSet<int>(groupCodesInActiveDocuments.Select(x => x.GroupCodeId));

			return groupCodes
				.Where(x => !groupCodeIdsInActiveDocuments.Contains(x.Code.TrueMarkGroupCode.Id))
				.ToList();
		}

		/// <summary>
		/// Расформировывает в нашей базе упаковки, бутылка которых использована в другом заказе, и их паллеты
		/// </summary>
		private async Task UnlinkGroupCodesWithBottlesInOtherOrdersAsync(
			ReceiptEdoTask receiptEdoTask,
			IReadOnlyCollection<TrueMarkAggregateCodeWithBottleInOtherOrder> groupCodesWithBottlesInOtherOrders,
			CancellationToken cancellationToken)
		{
			await _trueMarkCodeService.UnlinkParentAggregateCodesAsync(
				_uow,
				receiptEdoTask.Id,
				Array.Empty<TrueMarkGroupCode>(),
				groupCodesWithBottlesInOtherOrders.Select(x => x.Usage.Code),
				cancellationToken);

			foreach(var groupCode in groupCodesWithBottlesInOtherOrders)
			{
				_logger.LogInformation(
					"Связи агрегата {AggregateCode} ({AggregateKind}) сняты при подготовке документа задачи {EdoTaskId} заказа {OrderId}: {Reason}",
					groupCode.DisplayCode,
					groupCode.Kind,
					receiptEdoTask.Id,
					receiptEdoTask.FormalEdoRequest.Order.Id,
					groupCode.Usage.ToReason());
			}
		}

		/// <summary>
		/// Переносит в поштучный подбор упаковки без кода проверки: в чеке код проверки обязателен
		/// </summary>
		private void MoveGroupCodesWithoutCheckCodeToIndividualSelection(
			ReceiptEdoTask receiptEdoTask,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			List<EdoTaskItem> unprocessedCodes)
		{
			foreach(var groupCode in groupCodesWithTaskItems.MoveGroupCodesWithoutCheckCodeToIndividualSelection(unprocessedCodes))
			{
				_logger.LogInformation(
					"Упаковка {AggregateCode} не идёт целиком в документ задачи {EdoTaskId} заказа {OrderId}: нет кода проверки",
					groupCode.IdentificationCode,
					receiptEdoTask.Id,
					receiptEdoTask.FormalEdoRequest.Order.Id);
			}
		}

		private async Task<IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>>> TakeGroupCodesWithTaskItems(
			List<EdoTaskItem> unprocessedTaskItems,
			CancellationToken cancellationToken
			)
		{
			// нашли все индивидуальные коды, которые содержатся в группах
			var codesThatContainedInGroup = unprocessedTaskItems
				.Where(x => x.ProductCode.SourceCode != null)
				.Where(x => x.ProductCode.SourceCode.IsInvalid == false)
				.Where(x => x.ProductCode.SourceCode.ParentGroupCodeId != null)
				.ToList()
				;

			// Неполные группы после проверки состава вернутся в индивидуальную обработку.
			unprocessedTaskItems.RemoveAll(x => codesThatContainedInGroup.Contains(x));

			var parentCodes = await GetParentGroupCodesAsync(
				codesThatContainedInGroup.Select(x => x.ProductCode.SourceCode),
				cancellationToken);

			var result = new Dictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>>();

			foreach(var parentCode in parentCodes)
			{
				var groupCodeIds = new HashSet<int>(parentCode.GetAllCodes()
					.Where(x => x.IsTrueMarkIdentificationCode)
					.Select(x => x.TrueMarkIdentificationCode.Id));
				var groupItems = codesThatContainedInGroup
					.Where(x => groupCodeIds.Contains(x.ProductCode.SourceCode.Id)).ToList();
				// Упаковку, код которой заменён, указать целиком нельзя
				var hasReplacedCode = groupItems.Any(x => x.ProductCode.ResultCode != null
					&& x.ProductCode.ResultCode.Id != x.ProductCode.SourceCode.Id);
				if(hasReplacedCode || !groupCodeIds.SetEquals(groupItems.Select(x => x.ProductCode.SourceCode.Id)))
				{
					unprocessedTaskItems.AddRange(groupItems);
					continue;
				}
				result.Add(parentCode, groupItems);
			}

			// нашли все групповые коды

			return result;
		}

		/// <summary>
		/// Упаковки, с которыми коды связаны напрямую, без повторов
		/// </summary>
		private async Task<IReadOnlyList<TrueMarkGroupCode>> GetParentGroupCodesAsync(
			IEnumerable<TrueMarkIdentificationCode> codes,
			CancellationToken cancellationToken)
		{
			var parentGroupCodeIds = codes
				.Where(x => x.ParentGroupCodeId != null)
				.Select(x => x.ParentGroupCodeId.Value)
				.Distinct();

			var groupCodes = new List<TrueMarkGroupCode>();

			foreach(var parentGroupCodeId in parentGroupCodeIds)
			{
				var groupCode = await _trueMarkCodeRepository.GetGroupCode(parentGroupCodeId, cancellationToken);

				if(groupCode != null)
				{
					groupCodes.Add(groupCode);
				}
			}

			return groupCodes;
		}

		private void UpdateReceiptMoneyPositions(EdoFiscalDocument currentFiscalDocument)
		{
			var order = currentFiscalDocument.ReceiptEdoTask.FormalEdoRequest.Order;

			var receiptSum = currentFiscalDocument.InventPositions
				.Sum(x =>  x.Price * x.Quantity - x.DiscountSum);

			var moneyPosition = new FiscalMoneyPosition
			{
				PaymentType = GetPaymentType(order.PaymentType),
				Sum = receiptSum
			};

			currentFiscalDocument.MoneyPositions.Clear();
			currentFiscalDocument.MoneyPositions.Add(moneyPosition);
		}

		private FiscalPaymentType GetPaymentType(PaymentType orderPaymentType)
		{
			switch(orderPaymentType)
			{
				case PaymentType.Terminal:
				case PaymentType.DriverApplicationQR:
				case PaymentType.SmsQR:
				case PaymentType.PaidOnline:
					return FiscalPaymentType.Card;
				default:
					return FiscalPaymentType.Cash;
			}
		}

		private List<(OrderItemEntity OrderItem, decimal DiscountPerSingleItem)> ExpandMarkedOrderItems(IEnumerable<OrderItemEntity> markedOrderItems)
		{
			// предоставляет каждую единицу товара отдельным элементом
			// с рассчитанной пропорциональной скидкой
			var expandedMarkedItems = markedOrderItems.SelectMany(orderItem =>
			{
				var multipliedItems = new List<(OrderItemEntity OrderItem, decimal DiscountPerSingleItem)>();
				var totalDiscount = orderItem.GetDiscountMoneyWithBonuses(orderItem.Count);

				decimal wholeDiscount = 0;
				//i == 1 чтобы пропуcтить последний элемент, у него расчет происходит из остатков
				for(int i = 1; i < orderItem.Count; i++)
				{
					var itemDiscount = 0m;
					if(wholeDiscount < totalDiscount)
					{
						var partDiscount = Math.Round(totalDiscount / orderItem.Count, 1);
						wholeDiscount += partDiscount;
						itemDiscount = partDiscount;
					}
					multipliedItems.Add((orderItem, itemDiscount));
				}

				//добавление последнего элемента с остатками от целой скидки
				var residueDiscount = totalDiscount - wholeDiscount;
				if(residueDiscount < 0)
				{
					residueDiscount = 0;
				}
				multipliedItems.Add((orderItem, residueDiscount));

				return multipliedItems;
			});

			return expandedMarkedItems.ToList();
		}

		/// <summary>
		/// Создает и подготавливает инвентарную позицию для одного экземпляра товара <br/>
		/// Сопоставляет по Gtin товара отсканированные коды и выбирает подходящий <br/>
		/// Создает новый код если не нашел подходящий <br/>
		/// Не подходящие коды заменяются кодами из пула
		/// </summary>
		/// <param name="unprocessedCodes">Список всех отсканированных кодов еще необработанных данным методом,
		/// после подбора код исключается из него</param>
		/// <param name="sourceCodeIdsWithUnavailableOwnCodes">Id исходных кодов, которые нельзя указать своими кодами</param>
		private async Task<FiscalInventPosition> PrepareMarkedInventPosition(
			ReceiptEdoTask receiptEdoTask,
			OrderItemEntity orderItem,
			List<EdoTaskItem> unprocessedCodes,
			ISet<int> sourceCodeIdsWithUnavailableOwnCodes,
			CancellationToken cancellationToken
			)
		{
			EdoTaskItem matchEdoTaskItem = null;

			var inventPosition = CreateInventPosition(orderItem);
			inventPosition.Quantity = 1;
			inventPosition.OrderItems = new ObservableList<OrderItemEntity> { orderItem };

			// Пытаемся найти совпадающий по Gtin код:

			// сначала у кого заполнен Result код: принятый без проблем или ранее назначенный из пула.
			// Назначенный из пула код не меняется при повторном подборе, иначе после трансфера
			// берется новый код, который снова требует трансфера
			var resultCodes = unprocessedCodes
				.Where(x => x.ProductCode.ResultCode != null)
				.Where(x => x.ProductCode.Problem == ProductCodeProblem.None
					|| x.ProductCode.SourceCodeStatus == SourceProductCodeStatus.Changed)
				.Where(x => !string.IsNullOrEmpty(x.ProductCode.ResultCode.CheckCodeValue))
				.Where(x => !IsOwnCodeUnavailable(x.ProductCode, sourceCodeIdsWithUnavailableOwnCodes));

			foreach(var gtin in orderItem.Nomenclature.Gtins)
			{
				matchEdoTaskItem = resultCodes
					.Where(x => x.ProductCode.ResultCode.Gtin == gtin.GtinNumber)
					.FirstOrDefault();
				if(matchEdoTaskItem != null)
				{
					inventPosition.EdoTaskItem = matchEdoTaskItem;
					unprocessedCodes.Remove(matchEdoTaskItem);
					return inventPosition;
				}
			}

			// затем у кого заполнен Source код без проблем и не сохранен в пул
			var sourceCodes = unprocessedCodes
				.Where(x => x.ProductCode.Problem == ProductCodeProblem.None
					&& x.ProductCode.SourceCode != null
					&& x.ProductCode.SourceCode.IsInvalid == false
					&& x.ProductCode.ResultCode == null
					&& x.ProductCode.SourceCodeStatus != SourceProductCodeStatus.SavedToPool
					&& !IsOwnCodeUnavailable(x.ProductCode, sourceCodeIdsWithUnavailableOwnCodes));
			
			foreach(var gtin in orderItem.Nomenclature.Gtins)
			{
				matchEdoTaskItem = sourceCodes
					.Where(x => x.ProductCode.SourceCode.Gtin == gtin.GtinNumber)
					.FirstOrDefault();

				if(matchEdoTaskItem != null)
				{
					matchEdoTaskItem.ProductCode.ResultCode = matchEdoTaskItem.ProductCode.SourceCode;
					matchEdoTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
					await _uow.SaveAsync(matchEdoTaskItem, cancellationToken: cancellationToken);

					inventPosition.EdoTaskItem = matchEdoTaskItem;
					unprocessedCodes.Remove(matchEdoTaskItem);
					return inventPosition;
				}
			}

			// затем у кого заполнен Source код,
			// но дефектный или задублированный или сохранен в пул
			// или его собственный код нельзя указать поштучно
			// и заполняем у него Result кодом из пула
			var ddCodes = unprocessedCodes
				.Where(x => x.ProductCode.SourceCode != null
					&& x.ProductCode.SourceCode.IsInvalid == false
					&& (x.ProductCode.ResultCode == null
						&& (x.ProductCode.Problem.IsIn(ProductCodeProblem.Defect, ProductCodeProblem.Duplicate)
							|| x.ProductCode.SourceCodeStatus == SourceProductCodeStatus.SavedToPool)
						|| IsOwnCodeUnavailable(x.ProductCode, sourceCodeIdsWithUnavailableOwnCodes)));

			foreach(var gtin in orderItem.Nomenclature.Gtins)
			{
				matchEdoTaskItem = ddCodes
					.Where(x => x.ProductCode.SourceCode.Gtin == gtin.GtinNumber)
					.FirstOrDefault();

				if(matchEdoTaskItem != null)
				{
					// запись кода из пула в result
					var identificationCode = await LoadCodeFromPool(
						gtin,
						GetOrderOrganizationInn(receiptEdoTask),
						cancellationToken);

					await _trueMarkCodeService.DisaggregateRelatedCodesAsync(_uow, identificationCode, cancellationToken);

					matchEdoTaskItem.ProductCode.ResultCode = identificationCode;
					matchEdoTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;
					await _uow.SaveAsync(matchEdoTaskItem, cancellationToken: cancellationToken);

					inventPosition.EdoTaskItem = matchEdoTaskItem;
					unprocessedCodes.Remove(matchEdoTaskItem);
					return inventPosition;
				}
			}

			// затем берем первый оставшийся не валидный код
			// и заполняем у него Result кодом из пула
			var invalidCodes = unprocessedCodes
				.Where(x => x.ProductCode.SourceCode == null || x.ProductCode.SourceCode.IsInvalid);
			
			foreach(var gtin in orderItem.Nomenclature.Gtins)
			{
				matchEdoTaskItem = invalidCodes.FirstOrDefault();
				if(matchEdoTaskItem != null)
				{
					TrueMarkIdentificationCode identificationCode = null;
						
					// запись кода из пула в result
					try
					{
						identificationCode = await LoadCodeFromPool(
							gtin,
							GetOrderOrganizationInn(receiptEdoTask),
							cancellationToken);

						await _trueMarkCodeService.DisaggregateRelatedCodesAsync(_uow, identificationCode, cancellationToken);
					}
					catch
					{
						_logger.LogInformation("Не получилось подобрать код из пула по gtin {Gtin}.  Пробуем подобрать код из пула по следуюущему gtin номенклатуры.",  gtin.GtinNumber);
						
						continue;
					}

					matchEdoTaskItem.ProductCode.ResultCode = identificationCode;
					matchEdoTaskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;
					await _uow.SaveAsync(matchEdoTaskItem, cancellationToken: cancellationToken);

					inventPosition.EdoTaskItem = matchEdoTaskItem;
					unprocessedCodes.Remove(matchEdoTaskItem);
					
					return inventPosition;
				}
			}

			// Если ничего не смогли подобрать, то создаем новую запись
			var code = await LoadCodeFromPool(
				orderItem.Nomenclature,
				GetOrderOrganizationInn(receiptEdoTask),
				cancellationToken);

			await _trueMarkCodeService.DisaggregateRelatedCodesAsync(_uow, code, cancellationToken);

			var newProductCode = new AutoTrueMarkProductCode
			{
				Problem = ProductCodeProblem.Unscanned,
				CustomerEdoRequest = receiptEdoTask.FormalEdoRequest,
				SourceCodeStatus = SourceProductCodeStatus.Changed,
				SourceCode = null,
				ResultCode = code
			};

			await _uow.SaveAsync(newProductCode, cancellationToken: cancellationToken);
			matchEdoTaskItem = new EdoTaskItem
			{
				CustomerEdoTask = receiptEdoTask,
				ProductCode = newProductCode
			};

			await _uow.SaveAsync(matchEdoTaskItem, cancellationToken: cancellationToken);
			receiptEdoTask.Items.Add(matchEdoTaskItem);

			inventPosition.EdoTaskItem = matchEdoTaskItem;
			return inventPosition;
		}

		/// <summary>
		/// Отсканированный код не заменён, и указать его поштучно нельзя
		/// </summary>
		private static bool IsOwnCodeUnavailable(TrueMarkProductCode productCode, ISet<int> sourceCodeIdsWithUnavailableOwnCodes)
		{
			var sourceCode = productCode.SourceCode;

			if(sourceCode == null || productCode.ResultCode != null && productCode.ResultCode.Id != sourceCode.Id)
			{
				return false;
			}

			return string.IsNullOrEmpty(sourceCode.CheckCodeValue)
				|| sourceCodeIdsWithUnavailableOwnCodes.Contains(sourceCode.Id);
		}

		/// <summary>
		/// Id упаковок исходных кодов задачи, указанных в действующих документах других задач
		/// </summary>
		private async Task<IReadOnlyCollection<int>> GetSourceCodesGroupCodeIdsInActiveDocumentsAsync(
			ReceiptEdoTask receiptEdoTask,
			CancellationToken cancellationToken)
		{
			// Упаковка могла быть отсканирована не целиком, поэтому проверяются упаковки всех отсканированных кодов
			var groupCodeIds = receiptEdoTask.Items
				.Select(x => x.ProductCode.SourceCode?.ParentGroupCodeId)
				.Where(x => x != null)
				.Select(x => x.Value)
				.Distinct()
				.ToArray();

			if(!groupCodeIds.Any())
			{
				return Array.Empty<int>();
			}

			var groupCodesInActiveDocuments = await _trueMarkCodeRepository.GetGroupCodesInActiveEdoDocumentsAsync(
				groupCodeIds,
				receiptEdoTask.Id,
				cancellationToken);

			return groupCodesInActiveDocuments.Select(x => x.GroupCodeId).Distinct().ToList();
		}

		/// <summary>
		/// Id исходных кодов задачи, которые нельзя указать своими кодами из-за упаковки, в которой они лежат
		/// </summary>
		/// <param name="receiptEdoTask">Задача чека</param>
		/// <param name="groupCodeIdsInActiveDocuments">Id упаковок, указанных в действующих документах других задач</param>
		/// <param name="notWholeGroupCodeIds">Id упаковок, которые нельзя указать в чеке целиком</param>
		/// <param name="groupCodesWithBottlesInOtherOrders">Упаковки, бутылка которых использована в другом заказе</param>
		private static ISet<int> GetSourceCodeIdsWithUnavailableOwnCodes(
			ReceiptEdoTask receiptEdoTask,
			IEnumerable<int> groupCodeIdsInActiveDocuments,
			IEnumerable<int> notWholeGroupCodeIds,
			IEnumerable<TrueMarkAggregateCodeWithBottleInOtherOrder> groupCodesWithBottlesInOtherOrders)
		{
			var groupCodeIds = new HashSet<int>(notWholeGroupCodeIds);
			groupCodeIds.ExceptWith(groupCodesWithBottlesInOtherOrders.Select(x => x.Code.TrueMarkGroupCode.Id));
			groupCodeIds.UnionWith(groupCodeIdsInActiveDocuments);

			return new HashSet<int>(receiptEdoTask.Items
				.Select(x => x.ProductCode.SourceCode)
				.Where(x => x?.ParentGroupCodeId != null && groupCodeIds.Contains(x.ParentGroupCodeId.Value))
				.Select(x => x.Id));
		}

		private async Task<TrueMarkIdentificationCode> LoadCodeFromPool(
			NomenclatureEntity nomenclature,
			string organizationInn,
			CancellationToken cancellationToken)
		{
			var gtins = nomenclature.Gtins.ToList();

			try
			{
				return await _trueMarkCodesPoolCodeProvider.TakeValidCodeAsync(
					_trueMarkCodesPool,
					gtins,
					organizationInn,
					cancellationToken);
			}
			catch(EdoCodePoolMissingCodeException ex)
			{
				throw new EdoProblemException(ex, gtins.Select(gtin => new EdoProblemGtinItem
				{
					Gtin = gtin
				}));
			}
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

		private string GetOrderOrganizationInn(ReceiptEdoTask receiptEdoTask)
		{
			return receiptEdoTask.FormalEdoRequest.Order.Contract.Organization.INN;
		}


		private EdoFiscalDocument PrepareFiscalDocument(ReceiptEdoTask receiptEdoTask, int documentIndex)
		{
			var order = receiptEdoTask.FormalEdoRequest.Order;
			var fiscalDocument = receiptEdoTask.FiscalDocuments.FirstOrDefault(x => x.Index == documentIndex);

			if(fiscalDocument == null)
			{
				var documentNumber = documentIndex > 0 
					? $"vod_{order.Id}_{documentIndex}" 
					: $"vod_{order.Id}";
				 
				fiscalDocument = new EdoFiscalDocument
				{
					ReceiptEdoTask = receiptEdoTask,
					Stage = FiscalDocumentStage.Preparing,
					Status = FiscalDocumentStatus.None,
					DocumentGuid = Guid.NewGuid(),
					DocumentNumber = documentNumber,
					DocumentType = FiscalDocumentType.Sale,
					CheckoutTime = order.TimeDelivered ?? DateTime.Now,
					Contact = _edoOrderContactProvider.GetContact(order).StringValue,
					//Для собственных нужд не заполняется
					ClientInn = null,
					CashierName = order.Contract?.Organization?.ActiveOrganizationVersion?.Leader?.ShortName,
					//По умолчанию не печатаем чеки
					PrintReceipt = false,
					Index = documentIndex
				};
				receiptEdoTask.FiscalDocuments.Add(fiscalDocument);
			}
			else
			{
				if(documentIndex > 0)
				{
					fiscalDocument.InventPositions.Clear();
					fiscalDocument.MoneyPositions.Clear();
				}
			}
				
			return fiscalDocument;
		}

		private FiscalInventPosition CreateInventPosition(OrderItemEntity orderItem)
		{
			return CreateInventPosition(new List<OrderItemEntity> { orderItem }, Math.Round(orderItem.Price, 2));
		}
		
		private FiscalInventPosition CreateInventPosition(IEnumerable<OrderItemEntity> orderItems, decimal pricePerItem)
		{
			if(orderItems.Select(x => x.Order.Id).Distinct().Count() > 1)
			{
				throw new InvalidOperationException("Нельзя создать товар в чеке для строк разных заказов");
			}

			if(orderItems.Select(x => x.Nomenclature.Id).Distinct().Count() > 1)
			{
				throw new InvalidOperationException("Нельзя создать товар в чеке для строк заказа с разной номенклатурой");
			}

			var nomenclature = orderItems.First().Nomenclature;
			var order = orderItems.First().Order;

			var inventPosition = new FiscalInventPosition
			{
				Name = nomenclature.OfficialName,
				Price = pricePerItem,
				OrderItems = new ObservableList<OrderItemEntity>(orderItems)
			};

			var organization = order.Contract?.Organization;

			var vatRateVersion = nomenclature.GetEffectiveVatRateVersion(organization, order.DeliveryDate);
			
			if(vatRateVersion == null)
			{
				throw new InvalidOperationException($"У товара #{nomenclature.Id} отсутствует версия НДС на дату доставки заказа #{order.Id}");
			}
			
			inventPosition.Vat = vatRateVersion.VatRate.ToFiscalVat();

			return inventPosition;
		}

		private async Task<bool> HasReceiptOnSumToday(ReceiptEdoTask receiptEdoTask, CancellationToken cancellationToken)
		{
			if(receiptEdoTask.FormalEdoRequest.Order.PaymentType != PaymentType.Cash)
			{
				return false;
			}

			var sum = receiptEdoTask.FormalEdoRequest.Order.OrderItems
				.Where(x => x.Count > 0)
				.Sum(x => x.Price * x.Count - x.GetDiscountMoneyWithBonuses(x.Count));

			var hasReceipt = await _edoRepository.HasReceiptOnSumToday(sum, cancellationToken);
			return hasReceipt;
		}
		
		private void TryRecalculateOrderVat(ReceiptEdoTask receiptEdoTask)
		{
			try
			{
				var order = receiptEdoTask.FormalEdoRequest.Order;
				var firstInventPosition = receiptEdoTask
					.FiscalDocuments
					.FirstOrDefault()?
					.InventPositions
					.FirstOrDefault();

				if(firstInventPosition != null)
				{
					var vatValue = firstInventPosition.Vat.ToAddedVat();

					if(order.OrderItems.Any(x => x.ValueAddedTax != vatValue))
					{
						order.RecalculateVat();
					}
				}
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Произошла ошибка при пересчете НДС в заказе");
			}
		}

		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
