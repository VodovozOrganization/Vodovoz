namespace Edo.Contracts.Messages.Events
{
	/// <summary>
	/// Событие обновления статуса документооборота в Диадоке
	/// </summary>
	public class DiadocDocflowUpdatedEvent
	{
		public const string Event = "diadoc-docflow-updated";

		/// <summary>
		/// Id исходящего документа ЭДО
		/// </summary>
		public int EdoOutgoingDocumentId { get; set; }

		/// <summary>
		/// Id задачи ЭДО
		/// </summary>
		public int EdoTaskId { get; set; }

		/// <summary>
		/// Статус документооборота
		/// </summary>
		public string DocFlowState { get; set; }

		/// <summary>
		/// Текст статуса
		/// </summary>
		public string StatusText { get; set; }

		/// <summary>
		/// Описание ошибки
		/// </summary>
		public string ErrorMessage { get; set; }

		/// <summary>
		/// Время изменения состояния
		/// </summary>
		public System.DateTime? StatusChangeTime { get; set; }

		/// <summary>
		/// Документ получен
		/// </summary>
		public bool IsReceived { get; set; }

		/// <summary>
		/// Статус аннулирования документооборота
		/// </summary>
		public string RevocationStatus { get; set; }

		/// <summary>
		/// Статус прослеживаемости в ГИС МТ «Честный ЗНАК»
		/// </summary>
		public string TrueMarkTraceabilityStatus { get; set; }

		/// <summary>
		/// Событие относится к извещению о получении
		/// </summary>
		public bool IsReceipt { get; set; }
	}
}
