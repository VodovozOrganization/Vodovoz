using Core.Infrastructure;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using MassTransit;
using Microsoft.Extensions.Logging;
using NHibernate.Criterion;
using NHibernate.Util;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TransactionalOutbox.MassTransit;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Settings.Edo;

namespace Edo.Admin
{
	public class EdoCancellationService
	{
		private readonly ILogger<EdoCancellationService> _logger;
		private readonly IUnitOfWork _uow;
		private readonly IEdoCancellationValidator _edoCancellationValidator;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeService;
		// UoW передаётся параметром: класс вызывается и с десктопа, где у диалогов свои UoW.
		// GetPublishEndpoint(uow) пишет сообщение в таблицы outbox в транзакции этого UoW.
		private readonly IUnitOfWorkOutbox<IBus> _outbox;
		private readonly IEdoRepository _edoRepository;
		private readonly IEdoSettings _edoSettings;

		public EdoCancellationService(
			ILogger<EdoCancellationService> logger,
			IUnitOfWork uow,
			IEdoCancellationValidator edoCancellationValidator,
			EdoProblemRegistrar edoProblemRegistrar,
			ITrueMarkCodeHierarchyService trueMarkCodeService,
			IUnitOfWorkOutbox<IBus> outbox,
			IEdoRepository edoRepository,
			IEdoSettings edoSettings
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_edoCancellationValidator = edoCancellationValidator ?? throw new ArgumentNullException(nameof(edoCancellationValidator));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_trueMarkCodeService = trueMarkCodeService ?? throw new ArgumentNullException(nameof(trueMarkCodeService));
			_outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
			_edoSettings = edoSettings ?? throw new ArgumentNullException(nameof(edoSettings));
		}

		public async Task CancelTask(
			int taskId, 
			string reason,
			bool needPublish,
			CancellationToken cancellationToken = default,
			IUnitOfWork uow = null,
			bool needCommit = true,
			bool needUnlinkAggregateCodes = false
		)
		{
			var unitOfWork = uow ?? _uow;

			var edoTask = await unitOfWork.Session.GetAsync<EdoTask>(taskId, cancellationToken);
			if(edoTask == null)
			{
				_logger.LogWarning("Задача №{TaskId} не найдена.", taskId);
				return;
			}

			var canCancel = _edoCancellationValidator.CanCancelEdoTask(edoTask);
			if(!canCancel)
			{
				return;
			}

			if(edoTask.TaskType == EdoTaskType.Transfer)
			{
				await CancelTransferTask(unitOfWork, (TransferEdoTask)edoTask, reason, needPublish, cancellationToken);
			}
			else
			{
				var orderTask = (OrderEdoTask)edoTask;
				await CancelOrderTask(unitOfWork, orderTask, reason, needPublish, cancellationToken);

				if(needUnlinkAggregateCodes)
				{
					await _trueMarkCodeService.UnlinkAggregateCodesAsync(
						unitOfWork,
						orderTask.Id,
						orderTask.Items.Select(x => x.ProductCode?.SourceCode),
						cancellationToken);
				}
			}

			await SolveActiveProblemsAsync(unitOfWork, edoTask, cancellationToken);

			if(needCommit)
			{
				await unitOfWork.CommitAsync(cancellationToken);
			}
		}

		private static async Task SolveActiveProblemsAsync(
			IUnitOfWork unitOfWork,
			EdoTask edoTask,
			CancellationToken cancellationToken)
		{
			if(edoTask.Problems == null)
			{
				return;
			}

			foreach(var problem in edoTask.Problems.Where(x => x.State == TaskProblemState.Active).ToList())
			{
				problem.State = TaskProblemState.Solved;
				await unitOfWork.SaveAsync(problem, cancellationToken: cancellationToken);
			}
		}

		/// <summary>
		/// Проверяет, что задача ЭДО должна быть отменена
		/// </summary>
		/// <param name="edoTask">Задача ЭДО</param>
		/// <returns>Результат проверки</returns>
		public bool IsEdoTaskMustBeCancelled(EdoTask edoTask)
		{
			if(!(edoTask is OrderEdoTask orderEdoTask))
			{
				return true;
			}

			return IsOrderPriceInvalid(orderEdoTask);
		}

		private bool IsOrderPriceInvalid(OrderEdoTask orderEdoTask)
		{
			var edoRequest = orderEdoTask.FormalEdoRequest;

			var isOrderPriceInvalid =
				edoRequest.Order.OrderItems.Any(x => x.ActualSum < 0) || edoRequest.Order.OrderSum <= 0;

			return isOrderPriceInvalid;
		}

		private async Task CancelOrderTask(
			IUnitOfWork uow,
			OrderEdoTask edoTask,
			string reason,
			bool needPublish,
			CancellationToken cancellationToken)
		{
			var orderDocument = await uow.Session.QueryOver<OrderEdoDocument>()
				.Where(x => x.DocumentTaskId == edoTask.Id)
				.SingleOrDefaultAsync(cancellationToken);

			if(orderDocument == null || orderDocument.Status.IsIn(EdoDocumentStatus.Cancelled, EdoDocumentStatus.Error))
			{
				await RejectProductCodesAsync(uow, edoTask, cancellationToken);
				edoTask.ProcessTaskCancellation(EdoTaskStatus.Cancelled, reason);
				
				await uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
				return;
			}

			edoTask.ProcessTaskCancellation(EdoTaskStatus.InCancellation, reason);
			await uow.SaveAsync(edoTask, cancellationToken: cancellationToken);

			if(needPublish)
			{
				var message = new RequestDocflowCancellationEvent
				{
					TaskId = edoTask.Id,
					Reason = reason
				};

				await _outbox.GetPublishEndpoint(uow).Publish(message, cancellationToken);
			}
		}
		
		private async Task CancelTransferTask(
			IUnitOfWork uow,
			TransferEdoTask transferEdoTask,
			string reason,
			bool needPublish,
			CancellationToken cancellationToken)
		{
			if(transferEdoTask.Status.IsIn(
				EdoTaskStatus.Completed,
				EdoTaskStatus.Cancelled,
				EdoTaskStatus.InCancellation
				))
			{
				return;
			}

			var transferDocument = await uow.Session.QueryOver<TransferEdoDocument>()
				.Where(x => x.TransferTaskId == transferEdoTask.Id)
				.SingleOrDefaultAsync(cancellationToken);

			if(transferDocument == null || transferDocument.Status == EdoDocumentStatus.Cancelled)
			{
				transferEdoTask.Status = EdoTaskStatus.Cancelled;
				transferEdoTask.CancellationReason = reason;

				await uow.SaveAsync(transferEdoTask, cancellationToken: cancellationToken);
				return;
			}

			transferEdoTask.Status = EdoTaskStatus.InCancellation;
			transferEdoTask.CancellationReason = reason;

			await uow.SaveAsync(transferEdoTask, cancellationToken: cancellationToken);

			if(needPublish)
			{
				var message = new RequestDocflowCancellationEvent
				{
					TaskId = transferEdoTask.Id,
					Reason = reason
				};

				await _outbox.GetPublishEndpoint(uow).Publish(message, cancellationToken);
			}
		}

		public async Task AcceptTransferTaskCancellation(int transferDocumentId, CancellationToken cancellationToken)
		{
			var transferDocument = await _uow.Session.GetAsync<TransferEdoDocument>(transferDocumentId, cancellationToken);
			if(transferDocument == null)
			{
				_logger.LogWarning("Документ №{TransferDocumentId} не найден.", transferDocumentId);
				return;
			}

			var transferTask = await _uow.Session.GetAsync<TransferEdoTask>(transferDocument.TransferTaskId, cancellationToken);
			if(transferTask == null)
			{
				_logger.LogWarning("Задача №{TaskId} не найдена.", transferDocument.TransferTaskId);
				return;
			}

			if(transferTask.Status != EdoTaskStatus.InCancellation)
			{
				_logger.LogWarning("Задача №{TaskId} не находится в процессе отмены.", transferDocument.TransferTaskId);
				return;
			}

			transferTask.Status = EdoTaskStatus.Cancelled;
			transferTask.EndTime = DateTime.Now;

			await _uow.SaveAsync(transferTask, cancellationToken: cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		public async Task AcceptOrderTaskCancellation(int orderDocumentId, CancellationToken cancellationToken)
		{
			var orderDocument = await _uow.Session.GetAsync<OrderEdoDocument>(orderDocumentId, cancellationToken);
			if(orderDocument == null)
			{
				_logger.LogWarning("Документ №{OrderDocumentId} не найден.", orderDocumentId);
				return;
			}

			var orderTask = await _uow.Session.GetAsync<OrderEdoTask>(orderDocument.DocumentTaskId, cancellationToken);
			if(orderTask == null)
			{
				_logger.LogWarning("Задача №{TaskId} не найдена.", orderDocument.DocumentTaskId);
				return;
			}

			if(orderTask.Status == EdoTaskStatus.Cancelled)
			{
				_logger.LogWarning("Задача №{TaskId} уже отменена.", orderDocument.DocumentTaskId);
				return;
			}

			if(orderTask.Status != EdoTaskStatus.InCancellation)
			{
				_logger.LogWarning("Задача №{TaskId} не находится в процессе отмены.", orderDocument.DocumentTaskId);
				await _edoProblemRegistrar.RegisterCustomProblem<DocflowCouldNotBeCompleted>(
					orderTask, cancellationToken, "Документооборот был отменен");
				return;
			}

			orderTask.Status = EdoTaskStatus.Cancelled;
			orderTask.EndTime = DateTime.Now;

			await RejectProductCodesAsync(_uow, orderTask, cancellationToken);

			await _uow.SaveAsync(orderTask, cancellationToken: cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		private async Task RejectProductCodesAsync(
			IUnitOfWork unitOfWork,
			OrderEdoTask orderTask,
			CancellationToken cancellationToken)
		{
			await ProcessAggregateCodesOnCancellationAsync(unitOfWork, orderTask, cancellationToken);
			await _trueMarkCodeService.RejectTaskProductCodesAsync(unitOfWork, orderTask, cancellationToken);
		}

		/// <summary>
		/// Агрегатные коды удаляются только у УПД клиенту не на перепродажу, коды документа которого прошли через ЧЗ,
		/// и только агрегатные коды, указанные в документе, с паллетами над ними
		/// </summary>
		private async Task ProcessAggregateCodesOnCancellationAsync(
			IUnitOfWork unitOfWork,
			OrderEdoTask orderTask,
			CancellationToken cancellationToken)
		{
			if(!(orderTask is DocumentEdoTask documentTask) || documentTask.DocumentType != EdoDocumentType.UPD)
			{
				LogAggregateCodesKeptOnCancellation(orderTask.Id, "документ задачи - не УПД клиенту (чек, тендер или счёт)");
				return;
			}

			var order = documentTask.FormalEdoRequest.Order;

			if(order.IsOrderForResale)
			{
				LogAggregateCodesKeptOnCancellation(documentTask.Id, "УПД на перепродажу, пригодность агрегатов проверяет сверка с ЧЗ");
				return;
			}

			var documentCodes = GetDocumentCodes(documentTask);

			if(documentCodes.Count == 0)
			{
				LogAggregateCodesKeptOnCancellation(documentTask.Id, "в документе задачи нет кодов");
				return;
			}

			var signs = await _edoRepository.GetOrderTaskCancellationSignsAsync(
				unitOfWork,
				documentTask.Id,
				order.Id,
				cancellationToken);

			if(!AreCodesPassedThroughTrueMark(documentTask.Id, signs))
			{
				return;
			}

			await _trueMarkCodeService.DeleteDocumentAggregateCodesAsync(
				unitOfWork,
				documentTask.Id,
				documentCodes.Where(x => x.GroupCode != null).Select(x => x.GroupCode).ToArray(),
				documentCodes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode).ToArray(),
				cancellationToken);
		}

		/// <summary>
		/// Коды документа задачи: из текущего УПД, а если его нет - из старой таблицы позиций УПД
		/// </summary>
		private static IReadOnlyList<(TrueMarkGroupCode GroupCode, TrueMarkIdentificationCode IndividualCode)> GetDocumentCodes(
			DocumentEdoTask documentTask)
		{
			if(documentTask.Upd != null)
			{
				return documentTask.Upd.InventPositions
					.SelectMany(x => x.Codes)
					.Where(x => x.GroupCode != null || x.IndividualCode != null)
					.Select(x => (x.GroupCode, x.IndividualCode))
					.ToList();
			}

			return documentTask.UpdInventPositions
				.SelectMany(x => x.Codes)
				.Where(x => x.GroupCode != null || x.IndividualCode != null)
				.Select(x => (x.GroupCode, x.IndividualCode))
				.ToList();
		}

		/// <summary>
		/// Прошли ли коды документов задачи через ЧЗ, определяет первый сработавший признак
		/// </summary>
		private bool AreCodesPassedThroughTrueMark(int edoTaskId, OrderTaskCancellationSignsNode signs)
		{
			if(signs is null)
			{
				throw new ArgumentNullException(nameof(signs));
			}

			if(signs.HasSuccessfulWithdrawal)
			{
				LogAggregateCodesDeletedOnCancellation(edoTaskId, "есть успешный вывод из оборота по задаче");
				return true;
			}

			var traceabilityStatuses = signs.Docflows.Select(x => x.TrueMarkTraceabilityStatus).ToArray();

			if(traceabilityStatuses.Contains(TrueMarkTraceabilityStatus.Accepted)
				|| traceabilityStatuses.Contains(TrueMarkTraceabilityStatus.CancellationAccepted)
				|| traceabilityStatuses.Contains(TrueMarkTraceabilityStatus.CancellationRejected))
			{
				LogAggregateCodesDeletedOnCancellation(edoTaskId, "положительный статус прослеживаемости ЧЗ");
				return true;
			}

			if(traceabilityStatuses.Contains(TrueMarkTraceabilityStatus.Rejected))
			{
				LogAggregateCodesKeptOnCancellation(edoTaskId, "статус прослеживаемости «Не принято ЧЗ»");
				return false;
			}

			if(signs.HasAcceptedDocument)
			{
				LogAggregateCodesDeletedOnCancellation(edoTaskId, "документ подписан клиентом");
				return true;
			}

			if(signs.Docflows.Any(x => !x.TrueMarkTraceabilityStatus.HasValue
				&& x.CreationTime < _edoSettings.TrueMarkTraceabilityStatusStorageStartDate))
			{
				LogAggregateCodesDeletedOnCancellation(
					edoTaskId,
					"документооборот создан до начала хранения статуса прослеживаемости ЧЗ, статуса нет");
				return true;
			}

			LogAggregateCodesKeptOnCancellation(edoTaskId, "признаков прохождения через ЧЗ нет");
			return false;
		}

		private void LogAggregateCodesDeletedOnCancellation(int edoTaskId, string basis) =>
			_logger.LogInformation(
				"Агрегаты документа задачи {EdoTaskId} удаляются при отмене, коды прошли через ЧЗ: {Basis}",
				edoTaskId,
				basis);

		private void LogAggregateCodesKeptOnCancellation(int edoTaskId, string reason) =>
			_logger.LogInformation("Агрегаты задачи {EdoTaskId} сохранены при отмене: {Reason}", edoTaskId, reason);
	}
}
