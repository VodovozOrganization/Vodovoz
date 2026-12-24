using System.Text.Json.Serialization;

namespace CustomerOrders.Contracts.V8.Sale.Templates
{
	/// <summary>
	/// Статус шаблона автозаказа
	/// </summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum TemplateStatusDto
	{
		/// <summary>
		/// Ожидание привязки токена оплаты
		/// </summary>
		AwaitingPaymentToken,

		/// <summary>
		/// Активен
		/// </summary>
		Active,

		/// <summary>
		/// Остановлен
		/// </summary>
		Paused,

		/// <summary>
		/// Требуются изменения параметров шаблона автозаказа
		/// (расхождения параметров или проблема с оплатой — см. статусDescription и recurrentPayment.hasPaymentProblem)
		/// </summary>
		RequiresAttention,

		/// <summary>
		/// Архивирован
		/// </summary>
		Archived
	}
}