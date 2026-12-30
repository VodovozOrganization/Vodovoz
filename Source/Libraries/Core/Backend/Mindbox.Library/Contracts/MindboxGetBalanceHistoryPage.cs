using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Пагинация запроса GetBalanceHistory
	/// </summary>
	public sealed class MindboxGetBalanceHistoryPage
	{
		/// <summary>
		/// Номер страницы
		/// </summary>
		[JsonPropertyName("pageNumber")]
		public int PageNumber { get; set; }

		/// <summary>
		/// Количество элементов на странице
		/// </summary>
		[JsonPropertyName("itemsPerPage")]
		public int ItemsPerPage { get; set; }
	}
}
