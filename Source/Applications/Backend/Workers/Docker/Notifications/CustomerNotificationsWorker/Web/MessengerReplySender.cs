using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Notifications.Delivery;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Отправляет ответ бота через тот же HTTP-канал, что используется для уведомлений
	/// </summary>
	public class MessengerReplySender : IMessengerReplySender
	{
		private readonly IReadOnlyDictionary<NotificationChannelKind, INotificationChannel> _channels;
		private readonly ILogger<MessengerReplySender> _logger;

		public MessengerReplySender(
			IEnumerable<INotificationChannel> channels,
			ILogger<MessengerReplySender> logger)
		{
			if(channels is null)
			{
				throw new ArgumentNullException(nameof(channels));
			}

			_channels = channels.ToDictionary(channel => channel.Kind);
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <inheritdoc/>
		public async Task SendAsync(
			NotificationChannelKind channelKind,
			string externalUserId,
			string text,
			CancellationToken cancellationToken = default,
			bool requestContact = false)
		{
			if(string.IsNullOrWhiteSpace(externalUserId) || string.IsNullOrWhiteSpace(text))
			{
				return;
			}

			if(!_channels.TryGetValue(channelKind, out var channel))
			{
				_logger.LogWarning("Не зарегистрирован канал {Channel} для ответа бота", channelKind);

				return;
			}

			var recipient = new NotificationRecipient(
				messengerAccounts: new Dictionary<NotificationChannelKind, string>
				{
					{ channelKind, externalUserId }
				});

			try
			{
				var result = await channel.SendAsync(
					new NotificationDeliveryMessage(0, text, requestsContact: requestContact),
					recipient,
					cancellationToken);

				if(!result.IsDelivered)
				{
					_logger.LogWarning(
						"Ответ бота в {Channel} пользователю {ExternalUserId} не доставлен: {Error}",
						channelKind,
						externalUserId,
						result.ErrorDescription);
				}
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogWarning(
					ex,
					"Не удалось отправить ответ бота в {Channel} пользователю {ExternalUserId}",
					channelKind,
					externalUserId);
			}
		}
	}
}
