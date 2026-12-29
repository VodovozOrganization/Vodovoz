namespace Notifications.Delivery
{
	/// <summary>
	/// Итог прохода по каскаду каналов.
	/// </summary>
	public enum NotificationCascadeOutcome
	{
		/// <summary>
		/// Сообщение ушло в один из каналов, каскад завершён
		/// </summary>
		Delivered = 0,

		/// <summary>
		/// Канал ответил временной ошибкой. К следующему каналу не переходим,
		/// чтобы не отправить сообщение дважды: повторяем тот же канал позже.
		/// </summary>
		Deferred = 1,

		/// <summary>
		/// Ни один канал не сработал
		/// </summary>
		Exhausted = 2,

		/// <summary>
		/// Время отправки уведомления вышло, попыток не было
		/// </summary>
		Expired = 3
	}
}
