namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос подписания входящего документа
	/// </summary>
	public class SignDocumentRequest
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
		/// Идентификатор подписываемой сущности
		/// </summary>
		public string ParentEntityId { get; set; }

		/// <summary>
		/// Содержимое подписываемого документа в base-64
		/// </summary>
		public string Content { get; set; }
	}
}
