using System;

namespace Notifications.Delivery
{
	/// <summary>
	/// Сообщение, которое нужно доставить получателю по каскаду каналов.
	/// </summary>
	public sealed class NotificationDeliveryMessage
	{
		/// <summary>
		/// Создаёт сообщение
		/// </summary>
		/// <param name="notificationId">Код уведомления в очереди</param>
		/// <param name="text">Текст сообщения</param>
		/// <param name="expiredTime">Время, после которого отправка не актуальна</param>
		/// <param name="messageType">Тип сообщения, определяющий каскад каналов</param>
		public NotificationDeliveryMessage(
			int notificationId,
			string text,
			DateTime? expiredTime = null,
			NotificationMessageType messageType = NotificationMessageType.Notification)
		{
			if(string.IsNullOrWhiteSpace(text))
			{
				throw new ArgumentException("Текст сообщения не заполнен", nameof(text));
			}

			NotificationId = notificationId;
			Text = text;
			ExpiredTime = expiredTime;
			MessageType = messageType;
		}

		/// <summary>
		/// Код уведомления в очереди, используется как локальный идентификатор сообщения у провайдера
		/// </summary>
		public int NotificationId { get; }

		/// <summary>
		/// Текст сообщения
		/// </summary>
		public string Text { get; }

		/// <summary>
		/// Время, после которого отправка не актуальна
		/// </summary>
		public DateTime? ExpiredTime { get; }

		/// <summary>
		/// Тип сообщения, определяющий каскад каналов
		/// </summary>
		public NotificationMessageType MessageType { get; }

		/// <summary>
		/// Проверяет, что сообщение ещё актуально на указанное время
		/// </summary>
		public bool IsExpired(DateTime now) =>
			ExpiredTime.HasValue && now > ExpiredTime.Value;
	}
}
