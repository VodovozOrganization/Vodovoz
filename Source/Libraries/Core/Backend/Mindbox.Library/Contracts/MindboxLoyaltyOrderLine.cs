using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderLine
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
		/// Товар в Mindbox
		/// </summary>
		[JsonPropertyName("product")]
		public MindboxProduct Product { get; set; }

		/// <summary>
		/// Количество товара
		/// </summary>
		[JsonPropertyName("quantity")]
		public decimal Quantity { get; set; }

		/// <summary>
		/// Тип единиц количества
		/// </summary>
		[JsonPropertyName("quantityType")]
		public string QuantityType { get; set; }

		/// <summary>
		/// Цена за единицу товара
		/// </summary>
		[JsonPropertyName("basePricePerItem")]
		public decimal BasePricePerItem { get; set; }

		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public MindboxLoyaltyOrderLineStatus Status { get; set; }
	}
}
