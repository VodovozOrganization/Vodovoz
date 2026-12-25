using System;

namespace SecureCodeSenderApi.Services
{
	/// <summary>
	/// Запрос на отправку кода подтверждения через сервис уведомлений
	/// </summary>
	public class NotificationApiSendRequest
	{
		/// <summary>
		/// Тип клиента: Physical или Legal
		/// </summary>
		public string ClientType { get; set; }

		/// <summary>
		/// Номер телефона получателя
		/// </summary>
		public string Phone { get; set; }

		/// <summary>
		/// Адрес электронной почты получателя
		/// </summary>
		public string Email { get; set; }

		/// <summary>
		/// Текст сообщения с кодом
		/// </summary>
		public string Text { get; set; }

		/// <summary>
		/// Время, после которого отправка не актуальна
		/// </summary>
		public DateTime? ExpiredTime { get; set; }

		/// <summary>
		/// Ключ идемпотентности запроса
		/// </summary>
		public string RequestId { get; set; }
	}
}
