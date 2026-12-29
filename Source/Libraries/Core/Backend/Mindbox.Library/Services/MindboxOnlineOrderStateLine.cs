using System.Text.Json.Serialization;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Позиция онлайн-заказа в снимке Mindbox
	/// </summary>
	public sealed class MindboxOnlineOrderStateLine
	{
		/// <summary>
		/// Идентификатор строки заказа в Mindbox
		/// </summary>
		[JsonPropertyName("lineId")]
		public string LineId { get; set; }

		/// <summary>
		/// Номер строки в заказе
		/// </summary>
		[JsonPropertyName("lineNumber")]
		public int LineNumber { get; set; }

		/// <summary>
		/// Идентификатор товара в Mindbox
		/// </summary>
		[JsonPropertyName("productId")]
		public string ProductId { get; set; }

		/// <summary>
		/// Количество товара
		/// </summary>
		[JsonPropertyName("quantity")]
		public decimal Quantity { get; set; }

		/// <summary>
		/// Цена за единицу товара
		/// </summary>
		[JsonPropertyName("basePricePerItem")]
		public decimal BasePricePerItem { get; set; }

		/// <summary>
		/// Количество списанных баллов
		/// </summary>
		[JsonPropertyName("bonusesWrittenOff")]
		public int BonusesWrittenOff { get; set; }

		/// <summary>
		/// Статус строки заказа в Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public MindboxOrderLineStatus Status { get; set; }
	}
}
