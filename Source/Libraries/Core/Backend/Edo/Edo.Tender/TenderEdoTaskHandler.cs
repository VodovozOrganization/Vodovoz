using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Edo.Admin;
using Edo.Common;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Validation;
using MassTransit;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using NHibernate;
using QS.DomainModel.UoW;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Edo.Tender
{
	/// <summary>
	/// Обработчик ЭДО задач по Тендеру
	/// </summary>
	public class TenderEdoTaskHandler : IDisposable
	{
		private readonly ILogger<TenderEdoTaskHandler> _logger;
		private readonly IUnitOfWork _uow;
		private readonly EdoTaskValidator _edoTaskValidator;
		private readonly EdoTaskItemTrueMarkStatusProviderFactory _edoTaskTrueMarkCodeCheckerFactory;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository;
		private readonly ITrueMarkCodesValidator _trueMarkTaskCodesValidator;
		private readonly TransferRequestCreator _transferRequestCreator;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly EdoCancellationService _edoCancellationService;
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeHierarchyService;

		public TenderEdoTaskHandler(
			ILogger<TenderEdoTaskHandler> logger,
			IUnitOfWork uow,
			EdoTaskValidator edoTaskValidator,
			EdoTaskItemTrueMarkStatusProviderFactory edoTaskTrueMarkCodeCheckerFactory,
			EdoProblemRegistrar edoProblemRegistrar,
			ITrueMarkCodeRepository trueMarkCodeRepository,
			ITrueMarkCodesValidator trueMarkTaskCodesValidator,
			TransferRequestCreator transferRequestCreator,
			IPublishEndpoint publishEndpoint, 
			EdoCancellationService edoCancellationService,
			ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService
		)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_edoTaskValidator = edoTaskValidator ?? throw new ArgumentNullException(nameof(edoTaskValidator));
			_edoTaskTrueMarkCodeCheckerFactory = edoTaskTrueMarkCodeCheckerFactory ??
			                                     throw new ArgumentNullException(nameof(edoTaskTrueMarkCodeCheckerFactory));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_trueMarkCodeRepository = trueMarkCodeRepository ?? throw new ArgumentNullException(nameof(trueMarkCodeRepository));
			_trueMarkTaskCodesValidator = trueMarkTaskCodesValidator ?? throw new ArgumentNullException(nameof(trueMarkTaskCodesValidator));
			_transferRequestCreator = transferRequestCreator ?? throw new ArgumentNullException(nameof(transferRequestCreator));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_edoCancellationService = edoCancellationService ?? throw new ArgumentNullException(nameof(edoCancellationService));
			_trueMarkCodeHierarchyService = trueMarkCodeHierarchyService
				?? throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
		}

		/// <summary>
		/// Обработка задачи по Тендеру и создание заявки на трансфер кодов
		/// </summary>
		/// <param name="tenderEdoTaskId"></param>
		/// <param name="cancellationToken"></param>
		public async Task HandleNew(int tenderEdoTaskId, CancellationToken cancellationToken)
		{
			var edoTask = await _uow.Session.GetAsync<TenderEdoTask>(tenderEdoTaskId, cancellationToken);

			if(edoTask == null)
			{
				_logger.LogInformation("Задача Id {TenderEdoTaskId} не найдена", tenderEdoTaskId);
				return;
			}

			if(edoTask.Stage != TenderEdoTaskStage.New)
			{
				_logger.LogInformation("Задача Id {TenderEdoTaskId} уже в работе", tenderEdoTaskId);
				return;
			}

			if(edoTask.FormalEdoRequest == null)
			{
				_logger.LogInformation("Задача Id {TenderEdoTaskId} не имеет связи с ЭДО заявкой", tenderEdoTaskId);
				return;
			}

			var reasonForLeaving = edoTask.FormalEdoRequest.Order.Client.ReasonForLeaving;

			if(reasonForLeaving != ReasonForLeaving.Tender)
			{
				_logger.LogInformation("Задача Id {TenderEdoTaskId} не для Тендера", tenderEdoTaskId);
				return;
			}

			// предзагрузка для ускорения
			var productCodes = await _uow.Session.QueryOver<TrueMarkProductCode>()
				.Fetch(SelectMode.Fetch, x => x.SourceCode)
				.Fetch(SelectMode.Fetch, x => x.ResultCode)
				.Where(x => x.CustomerEdoRequest.Id == edoTask.FormalEdoRequest.Id)
				.ListAsync(cancellationToken);

			var taskCodes = await _uow.Session.QueryOver<EdoTaskItem>()
				.Fetch(SelectMode.Fetch, x => x.ProductCode)
				.Fetch(SelectMode.Fetch, x => x.ProductCode.SourceCode)
				.Fetch(SelectMode.Fetch, x => x.ProductCode.ResultCode)
				.Where(x => x.CustomerEdoTask.Id == edoTask.Id)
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
					"значит отправка будет производиться другой задачей", tenderEdoTaskId);
				return;
			}

			try
			{
				if(_edoCancellationService.IsEdoTaskMustBeCancelled(edoTask))
				{
					var reason = "Проблема с составом заказа. Сумма заказа или одна из позиций заказа меньше нуля";
				
					await _edoCancellationService.CancelTask(tenderEdoTaskId, reason, false, cancellationToken);
					return;
				}
				
				var trueMarkCodesChecker = _edoTaskTrueMarkCodeCheckerFactory.Create(edoTask);
				var isValid = await _edoTaskValidator.Validate(edoTask, cancellationToken, trueMarkCodesChecker);

				if(!isValid)
				{
					return;
				}

				await HandleNewTenderDocument(edoTask, trueMarkCodesChecker, cancellationToken);
			}
			catch(EdoProblemException ex)
			{
				var registered = await _edoProblemRegistrar.TryRegisterExceptionProblem(edoTask, ex, cancellationToken);
				if(!registered)
				{
					throw;
				}
			}
			catch(Exception ex) when(ex.InnerException is MySqlException)
			{
				var mysqlException = (MySqlException)ex.InnerException;
				if(mysqlException.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
				{
					var edoException = new CodeDuplicatedException(mysqlException.Message);
					var registered = await _edoProblemRegistrar.TryRegisterExceptionProblem(edoTask, edoException, cancellationToken);
					if(!registered)
					{
						throw;
					}
				}
			}
			catch(Exception ex)
			{
				var registered = await _edoProblemRegistrar.TryRegisterExceptionProblem(edoTask, ex, cancellationToken);
				if(!registered)
				{
					throw;
				}
			}
		}

		private async Task HandleNewTenderDocument(
			TenderEdoTask tenderEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken
		)
		{
			// До назначения итоговых кодов и запроса на перенос: занятый код задача указать не может
			await _trueMarkCodeHierarchyService.ThrowIfTaskCodesUsedInOtherOrdersAsync(
				_uow,
				tenderEdoTask.Items,
				tenderEdoTask.FormalEdoRequest.Order.Id,
				cancellationToken);

			foreach(var taskItem in tenderEdoTask.Items)
			{
				if(taskItem.ProductCode.ResultCode == null)
				{
					taskItem.ProductCode.ResultCode = taskItem.ProductCode.SourceCode;
					taskItem.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
				}
			}

			trueMarkCodesChecker.ClearCache();
			var taskValidationResult = await _trueMarkTaskCodesValidator.ValidateAsync(
				tenderEdoTask,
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

			tenderEdoTask.Status = EdoTaskStatus.InProgress;

			TransferRequestCreatedEvent message = null;
			if(taskValidationResult.ReadyToSell)
			{
				tenderEdoTask.Stage = TenderEdoTaskStage.Sending;
			}
			else
			{
				// До запроса на перенос: связи кодов здесь не меняются
				await ReconcileAggregateCodesAsync(tenderEdoTask, trueMarkCodesChecker, cancellationToken);

				var iteration = await _transferRequestCreator.CreateTransferRequests(
					_uow,
					tenderEdoTask,
					trueMarkCodesChecker,
					cancellationToken
				);

				tenderEdoTask.Stage = TenderEdoTaskStage.Transfering;
				message = new TransferRequestCreatedEvent
				{
					TransferIterationId = iteration.Id
				};
			}

			await _uow.SaveAsync(tenderEdoTask, cancellationToken: cancellationToken);

			if(message != null)
			{
				await _publishEndpoint.Publish(message, cancellationToken);
			}

			await _uow.CommitAsync(cancellationToken);
		}

		/// <summary>
		/// Сверка агрегатных кодов над кодами задачи с ЧЗ без изменения базы, конфликт - исключение
		/// </summary>
		private async Task ReconcileAggregateCodesAsync(
			TenderEdoTask tenderEdoTask,
			EdoTaskItemTrueMarkStatusProvider trueMarkCodesChecker,
			CancellationToken cancellationToken)
		{
			var aggregateCodes = _trueMarkCodeHierarchyService.GetAggregateCodesContaining(_uow, tenderEdoTask.Items.GetCodesToSpecify());

			if(!aggregateCodes.Any())
			{
				return;
			}

			var reconciliations = await _trueMarkCodeHierarchyService.ReconcileAggregateCodesAsync(
				aggregateCodes,
				await trueMarkCodesChecker.GetItemsStatusesAsync(cancellationToken),
				tenderEdoTask.FormalEdoRequest.Order.Contract.Organization.INN,
				cancellationToken);

			_trueMarkCodeHierarchyService.ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(_uow, reconciliations, Array.Empty<int>());
		}

		// handle transfered
		// Entry stage: Transfering
		// Validated stage: Transfering
		// Changed to: Sending
		// [событие от transfer]
		// (проверяет выполнены ли переносы и переводит в Sending)
		public async Task HandleTransfered(int transferIterationId, CancellationToken cancellationToken)
		{
			var transferIteration = await _uow.Session.GetAsync<TransferEdoRequestIteration>(transferIterationId, cancellationToken);
			if(transferIteration == null)
			{
				_logger.LogInformation("Итерация трансфера Id {TransferIterationId} не найдена", transferIterationId);
				return;
			}

			var edoTask = transferIteration.OrderEdoTask.As<TenderEdoTask>();
			if(edoTask == null)
			{
				_logger.LogInformation("Невозможно выполнить завершение трансфера, " +
				                       "так как задача Id {TenderEdoTaskId} не найдена", transferIteration.OrderEdoTask.Id);
				return;
			}

			if(edoTask.FormalEdoRequest == null)
			{
				_logger.LogInformation("Невозможно выполнить завершение трансфера, " +
				                       "так как задача Id {TenderEdoTaskId} не связана ни с одной клиенсткой заявкой",
					transferIteration.OrderEdoTask.Id);
				return;
			}

			if(edoTask.Status == EdoTaskStatus.Completed
				|| edoTask.Status == EdoTaskStatus.Cancelled
				|| edoTask.Status == EdoTaskStatus.InCancellation)
			{
				_logger.LogInformation("Невозможно выполнить завершение трансфера, " +
				                       "так как задача Id {TenderEdoTaskId} находится в статусе {TaskStatus}", edoTask.Id, edoTask.Status);
				return;
			}

			if(edoTask.Stage != TenderEdoTaskStage.Transfering)
			{
				_logger.LogInformation("Невозможно выполнить завершение трансфера, " +
				                       "так как задача Id {TenderEdoTaskId} находится не на стадии трансфера, " +
				                       "а на стадии {DocumentEdoTaskStage}",
					edoTask.Id, edoTask.Stage);
				return;
			}

			try
			{
				// Проверяем коды после трансфера, пока они еще не доступны для выгрузки.
				var trueMarkCodesChecker = _edoTaskTrueMarkCodeCheckerFactory.Create(edoTask);
				var taskValidationResult = await _trueMarkTaskCodesValidator.ValidateAsync(
					edoTask, trueMarkCodesChecker, cancellationToken);

				if(!taskValidationResult.IsAllValid && edoTask.Stage == TenderEdoTaskStage.New)
				{
					await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
					await _publishEndpoint.Publish(new TenderTaskCreatedEvent { TenderEdoTaskId = edoTask.Id }, cancellationToken);
					await _uow.CommitAsync(cancellationToken);
					return;
				}

				edoTask.Status = EdoTaskStatus.InProgress;
				edoTask.Stage = TenderEdoTaskStage.Sending;

				await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
				await _uow.CommitAsync(cancellationToken);
			}
			catch(EdoProblemException ex)
			{
				var registered = await _edoProblemRegistrar.TryRegisterExceptionProblem(edoTask, ex, cancellationToken);
				if(!registered)
				{
					throw;
				}
			}
			catch(Exception ex)
			{
				var registered = await _edoProblemRegistrar.TryRegisterExceptionProblem(edoTask, ex, cancellationToken);
				if(!registered)
				{
					throw;
				}
			}
		}
		
		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
