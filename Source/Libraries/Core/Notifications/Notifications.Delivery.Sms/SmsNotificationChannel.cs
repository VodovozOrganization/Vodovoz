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
		private readonly SmsNotificationChannelOptions _options;

		/// <summary>
		/// Создаёт канал
		/// </summary>
		/// <param name="smsSender">Отправщик смс сообщений</param>
		public SmsNotificationChannel(ISmsSender smsSender)
		{
			_smsSender = smsSender ?? throw new ArgumentNullException(nameof(smsSender));
			_options = new SmsNotificationChannelOptions();
		}

		/// <summary>
		/// Создаёт канал с настройками
		/// </summary>
		/// <param name="smsSender">Отправщик смс сообщений</param>
		/// <param name="options">Настройки канала</param>
		public SmsNotificationChannel(ISmsSender smsSender, SmsNotificationChannelOptions options)
			: this(smsSender)
		{
			_options = options ?? new SmsNotificationChannelOptions();
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.Sms;

		/// <inheritdoc/>
		public bool CanDeliver(NotificationRecipient recipient) =>
			recipient != null
			&& recipient.HasPhoneNumber
			&& IsAllowed(recipient);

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

			if(recipient == null || !recipient.HasPhoneNumber)
			{
				return Task.FromResult(NotificationDeliveryResult.NotApplicable(
					"У получателя не заполнен номер телефона"));
			}

			if(!IsAllowed(recipient))
			{
				return Task.FromResult(NotificationDeliveryResult.NotApplicable(
					"Отправка СМС на этот номер ограничена тестовой настройкой"));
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

		private bool IsAllowed(NotificationRecipient recipient) =>
			!_options.AllowOnlyMessengerAccountPhones
			|| recipient.PhoneRegisteredInMessengerAccounts;
	}
}
