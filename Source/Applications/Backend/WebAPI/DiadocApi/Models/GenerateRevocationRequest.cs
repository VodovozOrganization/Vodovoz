namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос генерации предложения об аннулировании
	/// </summary>
	public class GenerateRevocationRequest
	{
		/// <summary>
		/// Идентификатор ЭДО-аккаунта (ящика), которому адресовано сообщение
		/// </summary>
		public string EdoAccountId { get; set; }

		/// <summary>
		/// Идентификатор сообщения
		/// </summary>
		public string MessageId { get; set; }

		/// <summary>
		/// Идентификатор вложения
		/// </summary>
		public string AttachmentId { get; set; }
	}
}
