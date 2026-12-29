using System.Text.Json.Serialization;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Статус строки заказа в Mindbox
	/// </summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum MindboxOrderLineStatus
	{
		/// <summary>
		/// Статус не распознан
		/// </summary>
		Unknown = 0,

		/// <summary>
		/// Строка создана
		/// </summary>
		Created = 1,

		/// <summary>
		/// Ожидает оплаты
		/// </summary>
		WaitingForPayment = 2,

		/// <summary>
		/// Собирается
		/// </summary>
		OrderCollecting = 3,

		/// <summary>
		/// Доставляется
		/// </summary>
		OrderDelivering = 4,

		/// <summary>
		/// Заказ выполнен
		/// </summary>
		OrderCompleted = 5,

		/// <summary>
		/// Строка отменена
		/// </summary>
		Canceled = 6,

		/// <summary>
		/// Товар возвращён
		/// </summary>
		Returned = 7,

		/// <summary>
		/// Заказ оплачен
		/// </summary>
		Paid = 8
	}
}
