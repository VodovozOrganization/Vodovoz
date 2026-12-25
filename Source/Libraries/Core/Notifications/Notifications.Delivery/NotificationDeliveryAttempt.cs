using System;

namespace Notifications.Delivery
{
	/// <summary>
	/// Одна попытка доставки в конкретный канал. Из попыток складывается журнал отправки,
	/// по которому потом считается аналитика: сколько сообщений ушло в каждый мессенджер.
	/// </summary>
	public sealed class NotificationDeliveryAttempt
	{
		/// <summary>
		/// Создаёт запись о попытке
		/// </summary>
		public NotificationDeliveryAttempt(
			NotificationChannelKind channelKind,
			NotificationDeliveryStatus status,
			string providerMessageId = null,
			string errorDescription = null,
			TimeSpan duration = default,
			bool isRecipientUnavailable = false)
		{
			ChannelKind = channelKind;
			Status = status;
			ProviderMessageId = providerMessageId;
			ErrorDescription = errorDescription;
			Duration = duration;
			IsRecipientUnavailable = isRecipientUnavailable;
		}

		/// <summary>
		/// Канал, в который была попытка
		/// </summary>
		public NotificationChannelKind ChannelKind { get; }

		/// <summary>
		/// Статус попытки
		/// </summary>
		public NotificationDeliveryStatus Status { get; }

		/// <summary>
		/// Идентификатор сообщения у провайдера
		/// </summary>
		public string ProviderMessageId { get; }

		/// <summary>
		/// Описание ошибки, если попытка не удалась
		/// </summary>
		public string ErrorDescription { get; }

		/// <summary>
		/// Сколько заняла попытка
		/// </summary>
		public TimeSpan Duration { get; }

		/// <summary>
		/// Канал сообщил, что получатель недоступен навсегда (бот заблокирован и т.п.)
		/// </summary>
		public bool IsRecipientUnavailable { get; }

		/// <inheritdoc/>
		public override string ToString() =>
			$"{ChannelKind}: {Status}"
			+ (string.IsNullOrWhiteSpace(ErrorDescription) ? string.Empty : $" ({ErrorDescription})");
	}
}
