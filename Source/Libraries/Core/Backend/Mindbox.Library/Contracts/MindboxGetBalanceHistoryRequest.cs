using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Запрос операции GetBalanceHistory
	/// </summary>
	public sealed class MindboxGetBalanceHistoryRequest
	{
		[JsonPropertyName("page")]
		public MindboxGetBalanceHistoryPage Page { get; set; }

		[JsonPropertyName("customer")]
		public MindboxGetBalanceHistoryCustomer Customer { get; set; }
	}
}
