namespace SecureCodeSenderApi.Configs
{
	/// <summary>
	/// Настройки обращения к сервису уведомлений для отправки кодов
	/// </summary>
	public class NotificationApiOptions
	{
		public const string Path = nameof(NotificationApiOptions);

		/// <summary>
		/// Базовый адрес сервиса уведомлений
		/// </summary>
		public string BaseUrl { get; set; }

		/// <summary>
		/// Ключ доступа, передаётся в заголовке X-Api-Key
		/// </summary>
		public string ApiKey { get; set; }

		/// <summary>
		/// Таймаут запроса в секундах
		/// </summary>
		public int TimeoutSeconds { get; set; } = 30;
	}
}
