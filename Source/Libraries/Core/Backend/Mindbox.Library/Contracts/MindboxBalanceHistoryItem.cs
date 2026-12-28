using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Баланс по одному балльному счёту
	/// </summary>
	public sealed class MindboxBalanceHistoryItem
	{
		/// <summary>
		/// Общее количество баллов
		/// </summary>
		[JsonPropertyName("total")]
		public decimal Total { get; set; }

		/// <summary>
		/// Доступное количество баллов
		/// </summary>
		[JsonPropertyName("available")]
		public decimal Available { get; set; }

		/// <summary>
		/// Заблокированное количество баллов
		/// </summary>
		[JsonPropertyName("blocked")]
		public decimal Blocked { get; set; }

		/// <summary>
		/// Системное имя балльного счета
		/// </summary>
		[JsonPropertyName("systemName")]
		public string SystemName { get; set; }

		/// <summary>
		/// Данные о ближайшем истечении срока действия баллов
		/// </summary>
		[JsonPropertyName("nearestExpiration")]
		public MindboxBalanceNearestExpiration NearestExpiration { get; set; }

		/// <summary>
		/// Тип балльного счета
		/// </summary>
		[JsonPropertyName("balanceType")]
		public MindboxAuthorizedCartBalanceType BalanceType { get; set; }
	}
}
