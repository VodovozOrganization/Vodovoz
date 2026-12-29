using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Ответ операции GetBalanceHistory
	/// </summary>
	public sealed class MindboxGetBalanceHistoryResponse
	{
		/// <summary>
		/// Статус ответа Mindbox
		/// </summary>
		[JsonPropertyName("status")]
		public string Status { get; set; }

		/// <summary>
		/// Список балансов клиента
		/// </summary>
		[JsonPropertyName("balances")]
		public List<MindboxBalanceHistoryItem> Balances { get; set; }
	}
}
