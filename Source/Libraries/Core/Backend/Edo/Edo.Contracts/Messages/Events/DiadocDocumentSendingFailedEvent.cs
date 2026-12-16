namespace Edo.Contracts.Messages.Events
{
	/// <summary>
	/// Событие окончательной ошибки отправки документа в Диадок
	/// </summary>
	public class DiadocDocumentSendingFailedEvent
	{
		public const string Event = "diadoc-document-sending-failed";

		/// <summary>
		/// Id исходящего документа ЭДО
		/// </summary>
		public int EdoOutgoingDocumentId { get; set; }

		/// <summary>
		/// Id задачи ЭДО
		/// </summary>
		public int EdoTaskId { get; set; }

		/// <summary>
		/// Описание ошибки
		/// </summary>
		public string ErrorMessage { get; set; }
	}
}
