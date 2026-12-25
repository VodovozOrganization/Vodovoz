namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Результат отправки кода через каскад
	/// </summary>
	public class OtpSendResponse
	{
		/// <summary>
		/// Код ушёл хотя бы в один канал
		/// </summary>
		public bool IsDelivered { get; set; }

		/// <summary>
		/// Итог каскада: Delivered, Deferred, Exhausted, Expired
		/// </summary>
		public string Outcome { get; set; }

		/// <summary>
		/// Канал, в который ушёл код
		/// </summary>
		public string Channel { get; set; }

		/// <summary>
		/// Идентификатор сообщения у провайдера; для Telegram Gateway это request_id для проверки кода
		/// </summary>
		public string ProviderMessageId { get; set; }

		/// <summary>
		/// Описание ошибки, если код не отправлен
		/// </summary>
		public string ErrorDescription { get; set; }
	}
}
