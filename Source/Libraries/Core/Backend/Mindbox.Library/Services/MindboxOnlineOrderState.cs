using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Состояние онлайн-заказа, отправленное или готовое к отправке в Mindbox
	/// </summary>
	public sealed class MindboxOnlineOrderState
	{
		/// <summary>
		/// Идентификатор онлайн-заказа ERP
		/// </summary>
		[JsonPropertyName("onlineOrderId")]
		public int OnlineOrderId { get; set; }

		/// <summary>
		/// Статус заказа в Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public MindboxOrderLineStatus Status { get; set; }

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
		/// Количество списанных баллов
		/// </summary>
		[JsonPropertyName("bonusesWrittenOff")]
		public int BonusesWrittenOff { get; set; }

		/// <summary>
		/// Количество баллов, которое будет начислено
		/// </summary>
		[JsonPropertyName("bonusesToEarn")]
		public int? BonusesToEarn { get; set; }

		/// <summary>
		/// Строки заказа
		/// </summary>
		[JsonPropertyName("lines")]
		public List<MindboxOnlineOrderStateLine> Lines { get; set; } = new List<MindboxOnlineOrderStateLine>();
	}
}
