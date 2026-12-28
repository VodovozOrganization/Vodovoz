using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Бонусная информация по балльному счёту в ответе GetOrderInfo
	/// </summary>
	public sealed class MindboxGetOrderInfoBonusInfo
	{
		/// <summary>
		/// Сумма списанных баллов
		/// </summary>
		[JsonPropertyName("spentAmount")]
		public decimal SpentAmount { get; set; }

		/// <summary>
		/// Сумма начисленных баллов
		/// </summary>
		[JsonPropertyName("earnedAmount")]
		public decimal EarnedAmount { get; set; }

		/// <summary>
		/// Тип балльного счета
		/// </summary>
		[JsonPropertyName("balanceType")]
		public MindboxAuthorizedCartBalanceType BalanceType { get; set; }
	}
}
