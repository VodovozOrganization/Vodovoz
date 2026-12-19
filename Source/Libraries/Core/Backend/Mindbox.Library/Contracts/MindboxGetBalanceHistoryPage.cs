using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Пагинация запроса GetBalanceHistory
	/// </summary>
	public sealed class MindboxGetBalanceHistoryPage
	{
		[JsonPropertyName("pageNumber")]
		public int PageNumber { get; set; }

		[JsonPropertyName("itemsPerPage")]
		public int ItemsPerPage { get; set; }
	}
}