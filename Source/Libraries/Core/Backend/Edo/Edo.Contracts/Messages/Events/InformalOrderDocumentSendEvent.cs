using TaxcomEdo.Contracts.Documents;

namespace Edo.Contracts.Messages.Events
{
	/// <summary>
	/// Событие отправки сформированного неформализованного документа заказа
	/// </summary>
	public class InformalOrderDocumentSendEvent
	{
		/// <summary>
		/// Идентификатор исходящего ЭДО документа
		/// </summary>
		public int DocumentId { get; set; }

		/// <summary>
		/// Идентификатор ЭДО документа счета
		/// </summary>
		public int BillDocumentId { get; set; }

		/// <summary>
		/// Данные документа для отправки ЭДО провайдеру
		/// </summary>
		public InfoForCreatingEdoInformalOrderDocument DocumentInfo { get; set; }
	}
}
