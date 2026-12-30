using System;
using System.Text.Json.Serialization;

namespace Mindbox.Library.Contracts
{
	/// <summary>
	/// Ближайшее сгорание бонусов
	/// </summary>
	public sealed class MindboxBalanceNearestExpiration
	{
		/// <summary>
		/// Общее количество баллов
		/// </summary>
		[JsonPropertyName("total")]
		public decimal Total { get; set; }

		/// <summary>
		/// Дата ближайшего истечения срока действия баллов
		/// </summary>
		[JsonPropertyName("date")]
		public DateTime? Date { get; set; }
	}
}
