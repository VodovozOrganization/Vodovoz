namespace Notifications.Delivery
{
	/// <summary>
	/// Тип сообщения, от которого зависит набор и порядок каналов каскада
	/// </summary>
	public enum NotificationMessageType
	{
		/// <summary>
		/// Обычное уведомление: статус заказа, доставка и т.п.
		/// </summary>
		Notification = 0,

		/// <summary>
		/// Код подтверждения для физического лица
		/// </summary>
		OtpPhysical = 1,

		/// <summary>
		/// Код подтверждения для юридического лица: отправляется только по электронной почте
		/// </summary>
		OtpLegal = 2
	}
}
