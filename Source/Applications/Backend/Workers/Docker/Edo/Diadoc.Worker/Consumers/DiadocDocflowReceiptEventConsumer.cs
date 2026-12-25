using System;
using System.Threading.Tasks;
using Edo.Contracts.Messages.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Edo.Diadoc.Worker.Consumers
{
	/// <summary>
	/// Обрабатывает события извещений о получении документооборота Диадока
	/// </summary>
	public class DiadocDocflowReceiptEventConsumer : IConsumer<DiadocDocflowUpdatedEvent>
	{
		private readonly ILogger<DiadocDocflowReceiptEventConsumer> _logger;

		public DiadocDocflowReceiptEventConsumer(ILogger<DiadocDocflowReceiptEventConsumer> logger)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		public Task Consume(ConsumeContext<DiadocDocflowUpdatedEvent> context)
		{
			var message = context.Message;

			if(!message.IsReceipt)
			{
				return Task.CompletedTask;
			}

			_logger.LogInformation(
				"Получено извещение по документообороту Диадока для документа ЭДО {EdoDocumentId}: {Status}",
				message.EdoOutgoingDocumentId,
				message.StatusText);

			return Task.CompletedTask;
		}
	}
}
