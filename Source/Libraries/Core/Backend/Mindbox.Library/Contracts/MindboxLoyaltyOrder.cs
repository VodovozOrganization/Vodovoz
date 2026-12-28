using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrder
	{
		/// <summary>
		/// Идентификаторы сущности в Mindbox
		/// </summary>
		[JsonPropertyName("ids")]
		public Dictionary<string, string> Ids { get; set; }

		/// <summary>
		/// Стоимость доставки
		/// </summary>
		[JsonPropertyName("deliveryCost")]
		public decimal DeliveryCost { get; set; }

		/// <summary>
		/// Итоговая стоимость заказа с учетом доставки
		/// </summary>
		[JsonPropertyName("totalPrice")]
		public decimal TotalPrice { get; set; }

		/// <summary>
		/// Информация о списании баллов
		/// </summary>
		[JsonPropertyName("bonusPoints")]
		public List<MindboxAuthorizedCartBonusPoint> BonusPoints { get; set; }

		/// <summary>
		/// Строки заказа
		/// </summary>
		[JsonPropertyName("lines")]
		public List<MindboxLoyaltyOrderLine> Lines { get; set; }
	}
}
