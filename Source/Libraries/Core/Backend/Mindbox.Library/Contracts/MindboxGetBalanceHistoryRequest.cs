using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Запрос операции GetBalanceHistory
	/// </summary>
	public sealed class MindboxGetBalanceHistoryRequest
	{
		/// <summary>
		/// Параметры постраничной выборки
		/// </summary>
		[JsonPropertyName("page")]
		public MindboxGetBalanceHistoryPage Page { get; set; }

		/// <summary>
		/// Данные клиента
		/// </summary>
		[JsonPropertyName("customer")]
		public MindboxGetBalanceHistoryCustomer Customer { get; set; }
	}
}
