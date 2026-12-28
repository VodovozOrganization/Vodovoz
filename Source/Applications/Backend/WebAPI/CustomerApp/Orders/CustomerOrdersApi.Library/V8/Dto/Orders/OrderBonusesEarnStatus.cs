using System.Text.Json.Serialization;

namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Статус начисления бонусов по заказу
	/// </summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum OrderBonusesEarnStatus
	{
		/// <summary>
		/// Бонусы ожидают начисления
		/// </summary>
		Pending = 0,
		/// <summary>
		/// Бонусы начислены
		/// </summary>
		Earned = 1
	}
}
