namespace Notifications.Delivery
{
	/// <summary>
	/// Каналы доставки уведомлений.
	/// </summary>
	/// <remarks>
	/// Значения перечисления задают порядок каскада по умолчанию:
	/// бот MAX, бот ВК, бот Telegram, отправка по номеру через VK Notify,
	/// отправка по номеру через MAX для бизнеса, СМС.
	/// Фактический порядок и включённость каналов задаются настройками.
	/// </remarks>
	public enum NotificationChannelKind
	{
		/// <summary>
		/// Бот MAX
		/// </summary>
		MaxBot = 1,

		/// <summary>
		/// Бот ВК
		/// </summary>
		VkBot = 2,

		/// <summary>
		/// Бот Telegram
		/// </summary>
		TelegramBot = 3,

		/// <summary>
		/// Отправка по номеру через VK Notify
		/// </summary>
		VkNotify = 4,

		/// <summary>
		/// Отправка по номеру через MAX для бизнеса
		/// </summary>
		MaxBusiness = 5,

		/// <summary>
		/// СМС
		/// </summary>
		Sms = 6,

		/// <summary>
		/// Telegram Gateway: отправка кодов подтверждения по номеру телефона
		/// </summary>
		TelegramGateway = 7,

		/// <summary>
		/// Электронная почта
		/// </summary>
		Email = 8
	}
}
