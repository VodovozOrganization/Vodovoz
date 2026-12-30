using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	public sealed class MindboxLoyaltyOrderLineStatusIds
	{
		/// <summary>
		/// Внешний идентификатор
		/// </summary>
		[JsonPropertyName("externalId")]
		public string ExternalId { get; set; }
	}
}
