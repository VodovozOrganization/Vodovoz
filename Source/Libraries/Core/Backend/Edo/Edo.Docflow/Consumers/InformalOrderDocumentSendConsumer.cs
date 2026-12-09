using Edo.Contracts.Messages.Events;
using MassTransit;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace Edo.Docflow.Consumers
{
	/// <summary>
	/// Консьюмер события отправки сформированного счета
	/// </summary>
	public class InformalOrderDocumentSendConsumer : IConsumer<InformalOrderDocumentSendEvent>
	{
		private readonly ILogger<InformalOrderDocumentSendConsumer> _logger;
		private readonly DocflowSendHandler _docflowHandler;

		public InformalOrderDocumentSendConsumer(
			ILogger<InformalOrderDocumentSendConsumer> logger,
			DocflowSendHandler docflowHandler
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_docflowHandler = docflowHandler ?? throw new ArgumentNullException(nameof(docflowHandler));
		}

		public async Task Consume(ConsumeContext<InformalOrderDocumentSendEvent> context)
		{
			var message = context.Message;
			try
			{
				_logger.LogInformation(
					"Обрабатываем событие {EventName}, DocumentId: {DocumentId}, BillDocumentId: {BillDocumentId}",
					nameof(InformalOrderDocumentSendEvent),
					message.DocumentId,
					message.BillDocumentId);

				await _docflowHandler.SendBillDocument(
					message.DocumentId,
					message.DocumentInfo,
					context.CancellationToken);
			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Ошибка при обработке события {EventName}, DocumentId: {DocumentId}",
					nameof(InformalOrderDocumentSendEvent),
					message.DocumentId);
				throw;
			}
		}
	}
}
