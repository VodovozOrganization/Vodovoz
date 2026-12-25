using System;
using System.Threading.Tasks;
using DiadocApi.Services;
using MassTransit;
using Microsoft.Extensions.Logging;
using Edo.Contracts.Messages.Events;

namespace Edo.Diadoc.Worker.Consumers
{
	/// <summary>
	/// Обрабатывает событие отправки УПД через Диадок
	/// </summary>
	public class DiadocDocflowSendEventConsumer : IConsumer<DiadocDocflowSendEvent>
	{
		private readonly ILogger<DiadocDocflowSendEventConsumer> _logger;
		private readonly DiadocApi.Services.DiadocUpdPreparationService _preparationService;
		private readonly DiadocApi.Services.DiadocRecipientBoxResolver _recipientBoxResolver;

		public DiadocDocflowSendEventConsumer(
			ILogger<DiadocDocflowSendEventConsumer> logger,
			DiadocApi.Services.DiadocUpdPreparationService preparationService,
			DiadocApi.Services.DiadocRecipientBoxResolver recipientBoxResolver)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_preparationService = preparationService ?? throw new ArgumentNullException(nameof(preparationService));
			_recipientBoxResolver = recipientBoxResolver ?? throw new ArgumentNullException(nameof(recipientBoxResolver));
		}

		public async Task Consume(ConsumeContext<DiadocDocflowSendEvent> context)
		{
			var message = context.Message;

			try
			{
				_logger.LogInformation(
					"Формируем УПД для Диадока по документу ЭДО {EdoDocumentId}",
					message.EdoOutgoingDocumentId);

				var toBoxId = await _recipientBoxResolver.ResolveAsync(
					message.UpdInfo?.Customer?.Organization?.Inn,
					string.IsNullOrWhiteSpace(message.ToBoxId)
						? message.UpdInfo?.Customer?.Organization?.EdoAccountId
						: message.ToBoxId,
					context.CancellationToken);

				await _preparationService.PrepareAsync(
					message.UpdInfo,
					message.EdoOutgoingDocumentId,
					message.EdoTaskId,
					toBoxId,
					context.CancellationToken);
			}
			catch(Exception exception)
			{
				_logger.LogError(
					exception,
					"Ошибка формирования УПД для Диадока по документу ЭДО {EdoDocumentId}",
					message.EdoOutgoingDocumentId);
				throw;
			}
		}
	}
}
