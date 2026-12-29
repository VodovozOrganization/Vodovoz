namespace SecureCodeSenderApi.Services
{
	/// <summary>
	/// Результат отправки кода через сервис уведомлений
	/// </summary>
	public class NotificationApiSendResponse
	{
		public bool IsDelivered { get; set; }

		public string Outcome { get; set; }

		/// <summary>
		/// Канал, в который ушёл код
		/// </summary>
		public string Channel { get; set; }

		/// <summary>
		/// Идентификатор запроса у провайдера
		/// </summary>
		public string ProviderMessageId { get; set; }

		public string ErrorDescription { get; set; }
	}
}
