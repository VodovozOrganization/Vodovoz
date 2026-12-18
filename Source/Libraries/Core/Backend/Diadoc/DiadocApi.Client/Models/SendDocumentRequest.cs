using System.Collections.Generic;

namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Запрос на отправку сообщения с документами
	/// </summary>
	public class SendDocumentRequest
	{
		public string EdoAccountId { get; set; }
		public string ToBoxId { get; set; }
		public string OperationId { get; set; }
		public int? EdoDocumentId { get; set; }
		public bool IsDraft { get; set; }
		public List<DocumentAttachmentModel> DocumentAttachments { get; set; } = new List<DocumentAttachmentModel>();
	}
}
