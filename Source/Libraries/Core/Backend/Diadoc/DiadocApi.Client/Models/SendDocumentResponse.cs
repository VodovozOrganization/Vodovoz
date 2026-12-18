namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Результат отправки сообщения
	/// </summary>
	public class SendDocumentResponse
	{
		public string MessageId { get; set; }
		public long TimestampTicks { get; set; }
	}
}
