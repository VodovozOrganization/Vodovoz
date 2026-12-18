using Edo.Contracts.Messages.Dto;

namespace DiadocApi.Client.Models
{
	/// <summary>
	/// Запрос подготовки УПД для отправки
	/// </summary>
	public class PrepareUpdRequest
	{
		public int EdoDocumentId { get; set; }
		public int EdoTaskId { get; set; }
		public string ToBoxId { get; set; }
		public UniversalTransferDocumentInfo Document { get; set; }
	}
}
