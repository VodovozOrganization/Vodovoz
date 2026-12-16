namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос генерации извещения о получении
	/// </summary>
	public class GenerateReceiptRequest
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

		/// <summary>
		/// Подписанные данные подписанта в base-64
		/// </summary>
		public string SignerContent { get; set; }
	}
}
