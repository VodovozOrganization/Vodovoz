using System.Collections.Generic;

namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос на отправку сообщения с документами
	/// </summary>
	public class SendDocumentRequest
	{
		/// <summary>
		/// Идентификатор ЭДО-аккаунта (ящика), которому адресовано сообщение
		/// </summary>
		public string EdoAccountId { get; set; }

		/// <summary>
		/// Идентификатор ящика получателя
		/// </summary>
		public string ToBoxId { get; set; }

		/// <summary>
		/// Идентификатор операции для идемпотентности
		/// </summary>
		public string OperationId { get; set; }

		/// <summary>
		/// Идентификатор исходящего документа ЭДО на нашей стороне.
		/// Используется для заполнения CustomDocumentId, если он не задан в документе
		/// </summary>
		public int? EdoDocumentId { get; set; }

		/// <summary>
		/// Отправлять как черновик
		/// </summary>
		public bool IsDraft { get; set; }

		/// <summary>
		/// Документы сообщения
		/// </summary>
		public List<DocumentAttachmentModel> DocumentAttachments { get; set; } = new List<DocumentAttachmentModel>();
	}
}
