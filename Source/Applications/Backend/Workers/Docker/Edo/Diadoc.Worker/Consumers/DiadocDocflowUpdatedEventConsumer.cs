using System;
using System.Threading.Tasks;
using Edo.Contracts.Messages.Events;
using Edo.Docflow;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using MassTransit;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Diadoc.Worker.Consumers
{
	/// <summary>
	/// Обрабатывает обновления статусов документооборота Диадока
	/// </summary>
	public class DiadocDocflowUpdatedEventConsumer : IConsumer<DiadocDocflowUpdatedEvent>
	{
		private readonly ILogger<DiadocDocflowUpdatedEventConsumer> _logger;
		private readonly EdoProblemRegistrar _problemRegistrar;
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly DocflowStatusUpdateHandler _docflowStatusUpdateHandler;

		public DiadocDocflowUpdatedEventConsumer(
			ILogger<DiadocDocflowUpdatedEventConsumer> logger,
			EdoProblemRegistrar problemRegistrar,
			IUnitOfWorkFactory uowFactory,
			DocflowStatusUpdateHandler docflowStatusUpdateHandler)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_problemRegistrar = problemRegistrar ?? throw new ArgumentNullException(nameof(problemRegistrar));
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_docflowStatusUpdateHandler = docflowStatusUpdateHandler ?? throw new ArgumentNullException(nameof(docflowStatusUpdateHandler));
		}

		public async Task Consume(ConsumeContext<DiadocDocflowUpdatedEvent> context)
		{
			var message = context.Message;

			await _docflowStatusUpdateHandler.HandleDocflowUpdatedEvent(
				new EdoDocflowUpdatedEvent
				{
					EdoDocumentId = message.EdoOutgoingDocumentId,
					DocFlowStatus = message.DocFlowState,
					TrueMarkTraceabilityStatus = message.TrueMarkTraceabilityStatus,
					StatusChangeTime = message.StatusChangeTime,
					IsReceived = message.IsReceived
				},
				context.CancellationToken);

			if(message.EdoTaskId <= 0)
			{
				return;
			}

			if(message.DocFlowState == "Error")
			{
				_logger.LogWarning(
					"Документооборот Диадока по задаче {EdoTaskId} завершился ошибкой: {Error}",
					message.EdoTaskId,
					message.ErrorMessage);

				await _problemRegistrar.RegisterCustomProblem<DiadocDocumentSendingFail>(
					message.EdoTaskId,
					context.CancellationToken,
					message.ErrorMessage);
				return;
			}

			if(message.DocFlowState == "Succeed" || message.DocFlowState == "Warning")
			{
				using var uow = _uowFactory.CreateWithoutRoot();
				var task = await uow.Session.GetAsync<EdoTask>(message.EdoTaskId, context.CancellationToken);

				if(task != null)
				{
					_problemRegistrar.SolveCustomProblem<DiadocDocumentSendingFail>(task);
					await uow.SaveAsync(task, cancellationToken: context.CancellationToken);
					await uow.CommitAsync(context.CancellationToken);
				}
			}
		}
	}
}
