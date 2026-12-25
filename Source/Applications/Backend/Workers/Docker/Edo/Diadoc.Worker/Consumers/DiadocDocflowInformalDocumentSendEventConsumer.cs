using System;
using System.Threading.Tasks;
using DiadocApi.Services;
using Edo.Contracts.Messages.Events;
using MassTransit;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace Edo.Diadoc.Worker.Consumers
{
	/// <summary>
	/// Обрабатывает событие отправки неформализованного документа или счёта через Диадок
	/// </summary>
	public class DiadocDocflowInformalDocumentSendEventConsumer : IConsumer<DiadocDocflowInformalDocumentSendEvent>
	{
		private readonly ILogger<DiadocDocflowInformalDocumentSendEventConsumer> _logger;
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly DiadocApi.Sdk.Configs.DiadocApiOptions _options;
		private readonly DiadocApi.Services.DiadocRecipientBoxResolver _recipientBoxResolver;

		public DiadocDocflowInformalDocumentSendEventConsumer(
			ILogger<DiadocDocflowInformalDocumentSendEventConsumer> logger,
			IUnitOfWorkFactory uowFactory,
			DiadocApi.Sdk.Configs.DiadocApiOptions options,
			DiadocApi.Services.DiadocRecipientBoxResolver recipientBoxResolver)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_recipientBoxResolver = recipientBoxResolver ?? throw new ArgumentNullException(nameof(recipientBoxResolver));
		}

		public async Task Consume(ConsumeContext<DiadocDocflowInformalDocumentSendEvent> context)
		{
			var message = context.Message;

			try
			{
				if(message.Content == null || message.Content.Length == 0)
				{
					throw new InvalidOperationException("Не передано содержимое документа");
				}

				var toBoxId = await _recipientBoxResolver.ResolveAsync(
					message.CounterpartyInn,
					message.ToBoxId,
					context.CancellationToken);

				using var uow = _uowFactory.CreateWithoutRoot();
				var container = new DiadocOutgoingContainer
				{
					CreationTime = DateTime.Now,
					EdoDocumentId = message.EdoOutgoingDocumentId,
					EdoTaskId = message.EdoTaskId,
					FromBoxId = _options.DefaultBoxId,
					ToBoxId = toBoxId,
					TypeNamedId = "Nonformalized",
					Function = "Nonformalized",
					Version = "1",
					Content = message.Content,
					Status = DiadocOutgoingContainerStatus.Pending
				};

				await uow.SaveAsync(container, cancellationToken: context.CancellationToken);
				await uow.CommitAsync(context.CancellationToken);
			}
			catch(Exception exception)
			{
				_logger.LogError(
					exception,
					"Ошибка постановки неформализованного документа в очередь Диадока по документу ЭДО {EdoDocumentId}",
					message.EdoOutgoingDocumentId);
				throw;
			}
		}
	}
}
