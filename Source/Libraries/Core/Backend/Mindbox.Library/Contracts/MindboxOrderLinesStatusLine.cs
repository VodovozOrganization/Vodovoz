using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Позиция в запросе смены статуса
	/// </summary>
	public sealed class MindboxOrderLinesStatusLine
	{
		/// <summary>
		/// Идентификатор строки заказа в Mindbox
		/// </summary>
		[JsonPropertyName("lineId")]
		public string LineId { get; set; }

		/// <summary>
		/// Количество товара
		/// </summary>
		[JsonPropertyName("quantity")]
		public decimal Quantity { get; set; }

		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public string Status { get; set; }
	}
}
