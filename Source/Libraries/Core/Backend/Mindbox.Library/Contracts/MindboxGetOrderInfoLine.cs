using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Позиция заказа в ответе GetOrderInfo
	/// </summary>
	public sealed class MindboxGetOrderInfoLine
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
		/// Итоговая стоимость строки заказа
		/// </summary>
		[JsonPropertyName("priceOfLine")]
		public decimal? PriceOfLine { get; set; }

		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public MindboxGetOrderInfoLineStatus Status { get; set; }

		/// <summary>
		/// Примененные к строке промоакции
		/// </summary>
		[JsonPropertyName("appliedPromotions")]
		public List<MindboxAppliedPromotion> AppliedPromotions { get; set; }
	}
}
