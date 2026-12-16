namespace Edo.Contracts.Messages.Events
{
	/// <summary>
	/// Событие отправки неформализованного документа или счёта через Диадок
	/// </summary>
	public class DiadocDocflowInformalDocumentSendEvent
	{
		public const string Event = "diadoc-docflow-informal-document-send";

		/// <summary>
		/// Код кабинета в ЭДО, от имени которого отправляется документ
		/// </summary>
		public string EdoAccount { get; set; }

		/// <summary>
		/// Идентификатор ящика получателя
		/// </summary>
		public string ToBoxId { get; set; }

		/// <summary>
		/// ИНН контрагента для определения его ящика в Диадоке
		/// </summary>
		public string CounterpartyInn { get; set; }

		/// <summary>
		/// Id исходящего документа по ЭДО
		/// </summary>
		public int EdoOutgoingDocumentId { get; set; }

		/// <summary>
		/// Id задачи по ЭДО, которая инициировала отправку документа
		/// </summary>
		public int EdoTaskId { get; set; }

		/// <summary>
		/// Имя файла
		/// </summary>
		public string FileName { get; set; }

		/// <summary>
		/// Содержимое файла
		/// </summary>
		public byte[] Content { get; set; }

		/// <summary>
		/// Является ли документ счётом
		/// </summary>
		public bool IsBill { get; set; }
	}
}
