using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Запрос операции изменения статуса позиций заказа
	/// </summary>
	public sealed class MindboxOrderLinesStatusRequest
	{
		/// <summary>
		/// Момент выполнения операции в UTC
		/// </summary>
		[JsonPropertyName("executionDateTimeUtc")]
		public System.DateTime ExecutionDateTimeUtc { get; set; }

		/// <summary>
		/// Название операции изменения статусов строк заказа
		/// </summary>
		[JsonPropertyName("orderLinesStatus")]
		public string OrderLinesStatus { get; set; }

		/// <summary>
		/// Данные заказа
		/// </summary>
		[JsonPropertyName("order")]
		public MindboxOrderLinesStatusOrder Order { get; set; }
	}
}
