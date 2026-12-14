using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Sms.External.Interface;

namespace Notifications.Delivery.Sms
{
	/// <summary>
	/// Канал доставки через смс-провайдера. Последний шаг каскада.
	/// </summary>
	public sealed class SmsNotificationChannel : INotificationChannel
	{
		private readonly ISmsSender _smsSender;

		/// <summary>
		/// Создаёт канал
		/// </summary>
		/// <param name="smsSender">Отправщик смс сообщений</param>
		public SmsNotificationChannel(ISmsSender smsSender)
		{
			_smsSender = smsSender ?? throw new ArgumentNullException(nameof(smsSender));
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.Sms;

		/// <inheritdoc/>
		public bool CanDeliver(NotificationRecipient recipient) =>
			recipient != null && recipient.HasPhoneNumber;

		/// <inheritdoc/>
		public Task<NotificationDeliveryResult> SendAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default)
		{
			if(message is null)
			{
				throw new ArgumentNullException(nameof(message));
			}

			if(!CanDeliver(recipient))
			{
				return Task.FromResult(NotificationDeliveryResult.NotApplicable(
					"У получателя не заполнен номер телефона"));
			}

			cancellationToken.ThrowIfCancellationRequested();

			var smsMessage = new SmsMessage(
				recipient.PhoneNumber,
				message.NotificationId.ToString(CultureInfo.InvariantCulture),
				message.Text);

			// SendSmsAsync у смс-провайдера не реализован, отправка синхронная.
			// Канал вызывается из фонового воркера, поэтому блокировка потока допустима.
			var status = _smsSender.SendSms(smsMessage);

			return Task.FromResult(SmsResponseStatusToDeliveryStatusConverter.Convert(status));
		}
	}
}
