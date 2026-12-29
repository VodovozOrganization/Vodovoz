using Edo.Contracts.Messages.Dto;

namespace Edo.Contracts.Messages.Events
{
	/// <summary>
	/// Событие для создания УПД по ЭДО через Диадок
	/// </summary>
	public class DiadocDocflowSendEvent
	{
		public const string Event = "diadoc-docflow-send";

		/// <summary>
		/// Код кабинета в ЭДО, от имени которого отправляется документ
		/// </summary>
		public string EdoAccount { get; set; }

		/// <summary>
		/// Идентификатор ящика получателя
		/// </summary>
		public string ToBoxId { get; set; }

		/// <summary>
		/// Id исходящего документа по ЭДО
		/// </summary>
		public int EdoOutgoingDocumentId { get; set; }

		/// <summary>
		/// Информация для создания УПД по ЭДО
		/// </summary>
		public UniversalTransferDocumentInfo UpdInfo { get; set; }

		/// <summary>
		/// Id задачи по ЭДО, которая инициировала отправку документа
		/// </summary>
		public int EdoTaskId { get; set; }
	}
}
