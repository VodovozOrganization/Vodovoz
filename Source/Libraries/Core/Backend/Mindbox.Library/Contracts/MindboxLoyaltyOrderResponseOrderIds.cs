using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderResponseOrderIds
	{
		/// <summary>
		/// Идентификатор заказа в Mindbox
		/// </summary>
		[JsonPropertyName("mindboxId")]
		public long? MindboxId { get; set; }

		/// <summary>
		/// Внешний идентификатор
		/// </summary>
		[JsonPropertyName("externalID")]
		public string ExternalId { get; set; }

		/// <summary>
		/// Идентификатор заказа в тестовом контуре ERP
		/// </summary>
		[JsonPropertyName("erptestOrderID")]
		public string ErpTestOrderId { get; set; }
	}
}
