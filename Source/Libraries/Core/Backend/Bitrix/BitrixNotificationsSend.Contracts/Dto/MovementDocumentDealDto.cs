using System.Text.Json.Serialization;

namespace BitrixNotificationsSend.Contracts.Dto
{
	/// <summary>
	/// Данные документа перемещения для создания сделки смарт-процесса в Битрикс24
	/// </summary>
	public class MovementDocumentDealDto
	{
		/// <summary>
		/// Id смарт-процесса в Битрикс24
		/// </summary>
		[JsonIgnore]
		public int EntityTypeId { get; set; }

		/// <summary>
		/// Id воронки смарт-процесса
		/// </summary>
		[JsonPropertyName("categoryId")]
		public int CategoryId { get; set; }

		/// <summary>
		/// Стадия, в которой создаётся сделка
		/// </summary>
		[JsonPropertyName("stageId")]
		public string StageId { get; set; }

		/// <summary>
		/// Название сделки
		/// </summary>
		[JsonPropertyName("title")]
		public string Title => $"Документ перемещения №{MovementDocumentId}";

		/// <summary>
		/// Номер документа перемещения
		/// </summary>
		[JsonIgnore]
		public int MovementDocumentId { get; set; }

		/// <summary>
		/// Id записи на создание сделки по документу перемещения
		/// </summary>
		[JsonIgnore]
		public int MovementDocumentBitrixDealId { get; set; }

		/// <summary>
		/// Ключ команды создания сделки в пакетном запросе, содержит id записи на создание сделки
		/// </summary>
		[JsonIgnore]
		public string DealCommandKey => $"movement_document_deal_{MovementDocumentBitrixDealId}";
	}
}
