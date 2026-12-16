using System;
using System.Threading.Tasks;
using Edo.Contracts.Messages.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Edo.Diadoc.Worker.Consumers
{
	/// <summary>
	/// Обрабатывает события аннулирования документооборота Диадока
	/// </summary>
	public class DiadocDocflowRevocationEventConsumer : IConsumer<DiadocDocflowUpdatedEvent>
	{
		private readonly ILogger<DiadocDocflowRevocationEventConsumer> _logger;

		public DiadocDocflowRevocationEventConsumer(ILogger<DiadocDocflowRevocationEventConsumer> logger)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		public Task Consume(ConsumeContext<DiadocDocflowUpdatedEvent> context)
		{
			var message = context.Message;

			if(string.IsNullOrWhiteSpace(message.RevocationStatus)
				|| message.RevocationStatus == "RevocationStatusNone"
				|| message.RevocationStatus == "UnknownRevocationStatus")
			{
				return Task.CompletedTask;
			}

			_logger.LogInformation(
				"Изменён статус аннулирования документооборота Диадока по документу ЭДО {EdoDocumentId}: {RevocationStatus}",
				message.EdoOutgoingDocumentId,
				message.RevocationStatus);

			return Task.CompletedTask;
		}
	}
}
