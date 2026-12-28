using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Заказ в ответе GetOrderInfo
	/// </summary>
	public sealed class MindboxGetOrderInfoOrder
	{
		/// <summary>
		/// Статус обработки заказа в Mindbox
		/// </summary>
		[JsonPropertyName("processingStatus")]
		public string ProcessingStatus { get; set; }

		/// <summary>
		/// Идентификаторы заказа
		/// </summary>
		[JsonPropertyName("ids")]
		public MindboxLoyaltyOrderResponseOrderIds Ids { get; set; }

		/// <summary>
		/// Итоговая стоимость заказа с учетом доставки
		/// </summary>
		[JsonPropertyName("totalPrice")]
		public decimal? TotalPrice { get; set; }

		/// <summary>
		/// Стоимость доставки
		/// </summary>
		[JsonPropertyName("deliveryCost")]
		public decimal? DeliveryCost { get; set; }

		/// <summary>
		/// Строки заказа
		/// </summary>
		[JsonPropertyName("lines")]
		public List<MindboxGetOrderInfoLine> Lines { get; set; }

		/// <summary>
		/// Информация о начисленных и списанных баллах по типам балльных счетов
		/// </summary>
		[JsonPropertyName("bonusPointsInfoPerBalanceTypes")]
		public List<MindboxGetOrderInfoBonusInfo> BonusPointsInfoPerBalanceType { get; set; }
	}
}
