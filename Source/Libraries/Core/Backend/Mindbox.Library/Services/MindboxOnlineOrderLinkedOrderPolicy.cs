using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Определяет действующие заказы онлайн-заказа для синхронизации с Mindbox
	/// </summary>
	public static class MindboxOnlineOrderLinkedOrderPolicy
	{
		/// <summary>
		/// Возвращает действующие заказы, исключая отменённые и недовезённые
		/// </summary>
		public static IReadOnlyList<Order> GetActiveOrders(IEnumerable<Order> orders)
		{
			if(orders is null)
			{
				return new List<Order>();
			}

			var undeliveryStatuses = OrderEntity.GetUndeliveryStatuses();

			return orders
				.Where(order => order != null && !undeliveryStatuses.Contains(order.OrderStatus))
				.ToList();
		}
	}
}
