namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Настройки приёма вебхуков ботов: секреты и версия текста согласия
	/// </summary>
	public class MessengerWebhooksOptions
	{
		public const string Path = "MessengerWebhooks";

		/// <summary>
		/// Версия текста согласия, которое показываем клиенту при привязке
		/// </summary>
		public string ConsentVersion { get; set; } = "2026-12-01";

		/// <summary>
		/// Секрет, который MAX присылает в заголовке X-Max-Bot-Api-Secret
		/// </summary>
		public string MaxSecret { get; set; }

		/// <summary>
		/// Строка подтверждения Callback API ВКонтакте
		/// </summary>
		public string VkConfirmationCode { get; set; }

		/// <summary>
		/// Секретный ключ Callback API ВКонтакте, если задан в настройках сообщества
		/// </summary>
		public string VkSecret { get; set; }

		/// <summary>
		/// Секрет в пути вебхука Telegram: /webhooks/telegram/{secret}
		/// </summary>
		public string TelegramSecret { get; set; }
	}
}
