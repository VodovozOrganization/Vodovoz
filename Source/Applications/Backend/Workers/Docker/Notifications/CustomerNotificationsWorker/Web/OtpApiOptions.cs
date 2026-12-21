namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Настройки API отправки OTP от сервиса OTP
	/// </summary>
	public class OtpApiOptions
	{
		public const string Path = "OtpApi";

		/// <summary>
		/// Ключ, который сервис OTP передаёт в заголовке X-Api-Key
		/// </summary>
		public string ApiKey { get; set; }

		/// <summary>
		/// Сколько запросов кодов разрешено одному получателю за окно
		/// </summary>
		public int MaxRequestsPerWindow { get; set; } = 5;

		/// <summary>
		/// Длина окна ограничения частоты в секундах
		/// </summary>
		public int WindowSeconds { get; set; } = 600;

		/// <summary>
		/// Сколько секунд хранится ответ по ключу идемпотентности
		/// </summary>
		public int IdempotencyTtlSeconds { get; set; } = 600;
	}
}
