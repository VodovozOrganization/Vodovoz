using System;
using Notifications.Delivery;
using QS.DomainModel.Entity;
using Vodovoz.Domain.Sms;

namespace Vodovoz.Domain.Notifications
{
	/// <summary>
	/// Журнал попыток доставки: одна строка на каждую попытку в конкретный канал.
	/// По нему считается аналитика — сколько сообщений ушло в каждый мессенджер.
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "попытки доставки уведомлений",
		Nominative = "попытка доставки уведомления")]
	public class NotificationSendAttempt : PropertyChangedBase, IDomainObject
	{
		private SmsNotification notification;
		private NotificationChannelKind channelKind;
		private NotificationDeliveryStatus status;
		private string providerMessageId;
		private string errorDescription;
		private DateTime attemptTime;
		private int durationMilliseconds;

		public virtual int Id { get; set; }

		/// <summary>
		/// Уведомление, в рамках которого была попытка
		/// </summary>
		public virtual SmsNotification Notification
		{
			get => notification;
			set => SetField(ref notification, value);
		}

		/// <summary>
		/// Канал, в который отправляли
		/// </summary>
		public virtual NotificationChannelKind ChannelKind
		{
			get => channelKind;
			set => SetField(ref channelKind, value);
		}

		/// <summary>
		/// Статус, который вернул канал
		/// </summary>
		public virtual NotificationDeliveryStatus Status
		{
			get => status;
			set => SetField(ref status, value);
		}

		/// <summary>
		/// Идентификатор сообщения на стороне провайдера
		/// </summary>
		public virtual string ProviderMessageId
		{
			get => providerMessageId;
			set => SetField(ref providerMessageId, value);
		}

		/// <summary>
		/// Описание ошибки, если попытка не удалась
		/// </summary>
		public virtual string ErrorDescription
		{
			get => errorDescription;
			set => SetField(ref errorDescription, value);
		}

		/// <summary>
		/// Время попытки
		/// </summary>
		public virtual DateTime AttemptTime
		{
			get => attemptTime;
			set => SetField(ref attemptTime, value);
		}

		/// <summary>
		/// Длительность попытки в миллисекундах
		/// </summary>
		public virtual int DurationMilliseconds
		{
			get => durationMilliseconds;
			set => SetField(ref durationMilliseconds, value);
		}

		public override string ToString() =>
			$"{ChannelKind}: {Status}";
	}
}
