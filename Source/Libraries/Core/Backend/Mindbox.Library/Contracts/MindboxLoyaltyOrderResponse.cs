using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderResponse
	{
		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public string Status { get; set; }

		/// <summary>
		/// Данные заказа
		/// </summary>
		[JsonPropertyName("order")]
		public MindboxLoyaltyOrderResponseOrder Order { get; set; }
	}
}
