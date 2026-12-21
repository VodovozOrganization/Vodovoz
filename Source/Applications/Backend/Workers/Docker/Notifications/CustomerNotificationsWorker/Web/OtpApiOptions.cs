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
	}
}
