using System;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Запрос на отправку кода подтверждения через каскад
	/// </summary>
	public class OtpSendRequest
	{
		/// <summary>
		/// Тип клиента: Physical — физлицо, Legal — юрлицо. По умолчанию физлицо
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
		/// Время, после которого код отправлять уже не нужно
		/// </summary>
		public DateTime? ExpiredTime { get; set; }

		/// <summary>
		/// Ключ идемпотентности: повторный запрос с тем же ключом вернёт сохранённый ответ без отправки
		/// </summary>
		public string RequestId { get; set; }
	}
}
