using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery
{
	/// <summary>
	/// Каскадная доставка уведомлений.
	/// </summary>
	/// <remarks>
	/// Каналы вызываются строго по одному и строго последовательно: следующий канал используется,
	/// только если предыдущий вернул статус, по которому переходить дальше можно.
	/// Временная ошибка (<see cref="NotificationDeliveryStatus.RetryLater"/>) останавливает каскад:
	/// сообщение может быть доставлено этим каналом позже, поэтому в следующий канал не стучимся.
	/// </remarks>
	public sealed class NotificationCascade : INotificationCascade
	{
		private readonly INotificationChannelSettings _settings;
		private readonly IReadOnlyDictionary<NotificationChannelKind, INotificationChannel> _channels;
		private readonly Func<DateTime> _utcNow;

		/// <summary>
		/// Создаёт каскад
		/// </summary>
		/// <param name="settings">Настройки: порядок и включённость каналов</param>
		/// <param name="channels">Все зарегистрированные каналы</param>
		/// <param name="utcNow">Источник текущего времени в UTC, по умолчанию — системные часы</param>
		public NotificationCascade(
			INotificationChannelSettings settings,
			IEnumerable<INotificationChannel> channels,
			Func<DateTime> utcNow = null)
		{
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));

			if(channels is null)
			{
				throw new ArgumentNullException(nameof(channels));
			}

			var channelList = channels.ToList();

			var duplicateKinds = channelList
				.GroupBy(channel => channel.Kind)
				.Where(group => group.Count() > 1)
				.Select(group => group.Key)
				.ToList();

			if(duplicateKinds.Any())
			{
				throw new ArgumentException(
					$"Каналы зарегистрированы повторно: {string.Join(", ", duplicateKinds)}",
					nameof(channels));
			}

			_channels = channelList.ToDictionary(channel => channel.Kind);
			_utcNow = utcNow ?? (() => DateTime.UtcNow);
		}

		/// <inheritdoc/>
		public Task<NotificationCascadeResult> DeliverAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default) =>
			DeliverAsync(message, recipient, null, cancellationToken);

		/// <inheritdoc/>
		public async Task<NotificationCascadeResult> DeliverAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			IReadOnlyCollection<NotificationChannelKind> skipChannels,
			CancellationToken cancellationToken = default)
		{
			if(message is null)
			{
				throw new ArgumentNullException(nameof(message));
			}

			if(recipient is null)
			{
				throw new ArgumentNullException(nameof(recipient));
			}

			cancellationToken.ThrowIfCancellationRequested();

			if(message.IsExpired(_utcNow()))
			{
				return new NotificationCascadeResult(
					NotificationCascadeOutcome.Expired,
					errorDescription: "Время отправки уведомления вышло");
			}

			var channelOrder = _settings.GetChannelOrder(message.MessageType);

			if(channelOrder is null || channelOrder.Count == 0)
			{
				return new NotificationCascadeResult(
					NotificationCascadeOutcome.Exhausted,
					errorDescription: "Не настроен ни один канал доставки");
			}

			var attempts = new List<NotificationDeliveryAttempt>();

			foreach(var channelKind in channelOrder)
			{
				cancellationToken.ThrowIfCancellationRequested();

				if(skipChannels != null && skipChannels.Contains(channelKind))
				{
					continue;
				}

				if(!_channels.TryGetValue(channelKind, out var channel))
				{
					attempts.Add(new NotificationDeliveryAttempt(
						channelKind,
						NotificationDeliveryStatus.NotApplicable,
						errorDescription: "Канал включён в настройках, но не зарегистрирован в приложении"));

					continue;
				}

				if(!channel.CanDeliver(recipient))
				{
					attempts.Add(new NotificationDeliveryAttempt(
						channelKind,
						NotificationDeliveryStatus.NotApplicable,
						errorDescription: "Канал недоступен получателю: нет привязки к мессенджеру или номера телефона"));

					continue;
				}

				var stopwatch = Stopwatch.StartNew();
				NotificationDeliveryResult result;

				try
				{
					result = await channel
						.SendAsync(message, recipient, cancellationToken)
						.ConfigureAwait(false);

					if(result is null)
					{
						throw new InvalidOperationException("Канал не вернул результат отправки");
					}
				}
				catch(OperationCanceledException)
				{
					throw;
				}
				catch(Exception ex)
				{
					result = NotificationDeliveryResult.RetryLater(
						$"Необработанная ошибка канала: {ex.Message}");
				}

				stopwatch.Stop();

				attempts.Add(new NotificationDeliveryAttempt(
					channelKind,
					result.Status,
					result.ProviderMessageId,
					result.ErrorDescription,
					stopwatch.Elapsed,
					result.IsRecipientUnavailable));

				switch(result.Status)
				{
					case NotificationDeliveryStatus.Sent:
					case NotificationDeliveryStatus.Accepted:
						return new NotificationCascadeResult(
							NotificationCascadeOutcome.Delivered,
							attempts,
							result.Status,
							channelKind,
							result.ProviderMessageId);

					case NotificationDeliveryStatus.RetryLater:
						return new NotificationCascadeResult(
							NotificationCascadeOutcome.Deferred,
							attempts,
							result.Status,
							channelKind,
							result.ProviderMessageId,
							result.ErrorDescription,
							result.RetryAfterUtc);

					case NotificationDeliveryStatus.NotApplicable:
					case NotificationDeliveryStatus.Failed:
						continue;

					default:
						throw new ArgumentOutOfRangeException(
							nameof(result),
							result.Status,
							"Неизвестный статус отправки");
				}
			}

			return new NotificationCascadeResult(
				NotificationCascadeOutcome.Exhausted,
				attempts,
				errorDescription: "Ни один канал не подтвердил отправку");
		}
	}
}
