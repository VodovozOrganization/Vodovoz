using System;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Документооборот, связанный с кодом маркировки
	/// </summary>
	public sealed class TrueMarkCodeHistoryDocumentFlow
	{
		/// <summary>
		/// Идентификатор исходящего документа
		/// </summary>
		public int OutgoingDocumentId { get; set; }

		/// <summary>
		/// Идентификатор заказа
		/// </summary>
		public int? OrderId { get; set; }

		/// <summary>
		/// Идентификатор задачи по заказу
		/// </summary>
		public int? OrderTaskId { get; set; }

		/// <summary>
		/// Тип ЭДО
		/// </summary>
		public EdoType EdoType { get; set; }

		/// <summary>
		/// Тип документа
		/// </summary>
		public EdoDocumentType DocumentType { get; set; }

		/// <summary>
		/// Статус документа
		/// </summary>
		public EdoDocumentStatus Status { get; set; }

		/// <summary>
		/// Время создания
		/// </summary>
		public DateTime CreationTime { get; set; }

		/// <summary>
		/// Время отправки
		/// </summary>
		public DateTime? SendTime { get; set; }

		/// <summary>
		/// Время приёма
		/// </summary>
		public DateTime? AcceptTime { get; set; }

		/// <summary>
		/// Состояние расхождения
		/// </summary>
		public EdoDiscrepancyState DiscrepancyState { get; set; }

		/// <summary>
		/// Идентификатор документооборота Такском
		/// </summary>
		public Guid? TaxcomDocflowId { get; set; }

		/// <summary>
		/// Статус документооборота Такском
		/// </summary>
		public EdoDocFlowStatus? TaxcomDocflowStatus { get; set; }

		/// <summary>
		/// Время изменения состояния документооборота Такском
		/// </summary>
		public DateTime? TaxcomStateChangeTime { get; set; }

		/// <summary>
		/// Признак получения документа
		/// </summary>
		public bool? IsReceived { get; set; }

		/// <summary>
		/// Сообщение об ошибке
		/// </summary>
		public string ErrorMessage { get; set; }
	}
}
