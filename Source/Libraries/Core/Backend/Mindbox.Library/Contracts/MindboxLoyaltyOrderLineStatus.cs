using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderLineStatus
	{
		/// <summary>
		/// Идентификаторы сущности в Mindbox
		/// </summary>
		[JsonPropertyName("ids")]
		public MindboxLoyaltyOrderLineStatusIds Ids { get; set; }
	}
}
