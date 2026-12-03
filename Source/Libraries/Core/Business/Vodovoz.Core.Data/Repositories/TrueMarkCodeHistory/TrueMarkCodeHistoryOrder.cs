using System;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Заказ, связанный с кодом маркировки
	/// </summary>
	public sealed class TrueMarkCodeHistoryOrder
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// Дата доставки
		/// </summary>
		public DateTime? DeliveryDate { get; set; }

		/// <summary>
		/// Статус заказа
		/// </summary>
		public OrderStatus OrderStatus { get; set; }
	}
}
