namespace DiadocApi.Models
{
	/// <summary>
	/// Результат отправки сообщения
	/// </summary>
	public class SendDocumentResponse
	{
		/// <summary>
		/// Идентификатор сообщения
		/// </summary>
		public string MessageId { get; set; }

		/// <summary>
		/// Время создания сообщения в тиках
		/// </summary>
		public long TimestampTicks { get; set; }
	}
}
