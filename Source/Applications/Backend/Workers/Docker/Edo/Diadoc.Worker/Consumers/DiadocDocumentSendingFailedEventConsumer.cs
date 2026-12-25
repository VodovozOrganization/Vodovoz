using System;
using System.Threading.Tasks;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Edo.Diadoc.Worker.Consumers
{
	/// <summary>
	/// Обрабатывает окончательную ошибку отправки документа в Диадок
	/// </summary>
	public class DiadocDocumentSendingFailedEventConsumer : IConsumer<DiadocDocumentSendingFailedEvent>
	{
		private readonly ILogger<DiadocDocumentSendingFailedEventConsumer> _logger;
		private readonly EdoProblemRegistrar _problemRegistrar;

		public DiadocDocumentSendingFailedEventConsumer(
			ILogger<DiadocDocumentSendingFailedEventConsumer> logger,
			EdoProblemRegistrar problemRegistrar)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_problemRegistrar = problemRegistrar ?? throw new ArgumentNullException(nameof(problemRegistrar));
		}

		public async Task Consume(ConsumeContext<DiadocDocumentSendingFailedEvent> context)
		{
			var message = context.Message;

			if(message.EdoTaskId <= 0)
			{
				return;
			}

			_logger.LogWarning(
				"Отправка документа Диадок по задаче {EdoTaskId} завершилась ошибкой: {Error}",
				message.EdoTaskId,
				message.ErrorMessage);

			await _problemRegistrar.RegisterCustomProblem<DiadocDocumentSendingFail>(
				message.EdoTaskId,
				context.CancellationToken,
				message.ErrorMessage);
		}
	}
}
