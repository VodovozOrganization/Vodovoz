using Edo.Contracts.Messages.Dto;

namespace DiadocApi.Models
{
	/// <summary>
	/// Запрос подготовки УПД для отправки
	/// </summary>
	public class PrepareUpdRequest
	{
		/// <summary>
		/// Идентификатор исходящего документа ЭДО на нашей стороне
		/// </summary>
		public int EdoDocumentId { get; set; }

		/// <summary>
		/// Идентификатор задачи ЭДО
		/// </summary>
		public int EdoTaskId { get; set; }

		/// <summary>
		/// Идентификатор ящика получателя
		/// </summary>
		public string ToBoxId { get; set; }

		/// <summary>
		/// Данные УПД
		/// </summary>
		public UniversalTransferDocumentInfo Document { get; set; }
	}
}
