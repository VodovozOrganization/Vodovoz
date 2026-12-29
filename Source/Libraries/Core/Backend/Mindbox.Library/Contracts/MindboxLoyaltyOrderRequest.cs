using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderRequest
	{
		/// <summary>
		/// Данные клиента
		/// </summary>
		[JsonPropertyName("customer")]
		public MindboxLoyaltyOrderCustomer Customer { get; set; }

		/// <summary>
		/// Данные заказа
		/// </summary>
		[JsonPropertyName("order")]
		public MindboxLoyaltyOrder Order { get; set; }
	}
}
