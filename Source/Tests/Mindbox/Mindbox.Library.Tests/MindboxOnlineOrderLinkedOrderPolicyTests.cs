using System.Collections.Generic;
using Mindbox.Library.Services;
using Vodovoz.Domain.Orders;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxOnlineOrderLinkedOrderPolicyTests
	{
		[Fact]
		public void GetActiveOrders_ReturnsOnlyOrdersWithoutUndeliveryStatus()
		{
			var oldOrder = new Order { OrderStatus = OrderStatus.DeliveryCanceled };
			var newOrder = new Order { OrderStatus = OrderStatus.Accepted };

			var activeOrders = MindboxOnlineOrderLinkedOrderPolicy.GetActiveOrders(
				new List<Order> { oldOrder, newOrder });

			var activeOrder = Assert.Single(activeOrders);
			Assert.Same(newOrder, activeOrder);
		}

		[Fact]
		public void GetActiveOrders_ReturnsEmpty_WhenOnlyUndeliveredOrdersExist()
		{
			var orders = new List<Order>
			{
				new Order { OrderStatus = OrderStatus.DeliveryCanceled },
				new Order { OrderStatus = OrderStatus.Canceled },
				new Order { OrderStatus = OrderStatus.NotDelivered }
			};

			var activeOrders = MindboxOnlineOrderLinkedOrderPolicy.GetActiveOrders(orders);

			Assert.Empty(activeOrders);
		}
	}
}
