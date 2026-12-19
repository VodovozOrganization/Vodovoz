namespace DiadocApi.Models
{
	/// <summary>
	/// Подписанное вложение документа или сервисного документа
	/// </summary>
	public class SignedAttachmentModel
	{
		/// <summary>
		/// Идентификатор сущности, к которой относится вложение
		/// </summary>
		public string ParentEntityId { get; set; }

		/// <summary>
		/// Содержимое в base-64
		/// </summary>
		public string Content { get; set; }

		/// <summary>
		/// Подпись в base-64
		/// </summary>
		public string Signature { get; set; }
	}
}
