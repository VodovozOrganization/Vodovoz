using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery.Tests
{
	/// <summary>
	/// Канал-заглушка: запоминает вызовы и возвращает заранее заданный результат.
	/// </summary>
	internal sealed class RecordingChannel : INotificationChannel
	{
		private readonly Func<NotificationDeliveryResult> _response;

		public RecordingChannel(
			NotificationChannelKind kind,
			Func<NotificationDeliveryResult> response = null,
			bool canDeliver = true)
		{
			Kind = kind;
			_response = response ?? (() => NotificationDeliveryResult.Sent());
			CanDeliverValue = canDeliver;
		}

		public NotificationChannelKind Kind { get; }

		public bool CanDeliverValue { get; set; }

		public int Calls { get; private set; }

		public List<NotificationChannelKind> CallOrder { get; set; }

		public bool CanDeliver(NotificationRecipient recipient) => CanDeliverValue;

		public Task<NotificationDeliveryResult> SendAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default)
		{
			Calls++;
			CallOrder?.Add(Kind);

			return Task.FromResult(_response());
		}
	}
}
