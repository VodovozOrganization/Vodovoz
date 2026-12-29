using System.Collections.Generic;
using Mindbox.Library.Services;
using NSubstitute;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Database.Mindbox;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Domain.Orders;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxOnlineOrderStateBuilderTests
	{
		private sealed class TestOrderItem : OrderItem
		{
			public TestOrderItem(Order order, Nomenclature nomenclature, decimal count, decimal price, string mindboxLineId)
			{
				Order = order;
				Nomenclature = nomenclature;
				Count = count;
				MindboxLineId = mindboxLineId;
				((IPrice)this).Price = price;
			}
		}

		private static MindboxOnlineOrderStateBuilder CreateBuilder()
		{
			return new MindboxOnlineOrderStateBuilder(
				Substitute.For<IMindboxSettings>(),
				Substitute.For<INomenclatureSettings>());
		}

		[Fact]
		public void BuildState_WhenOrderTransferredWithUndelivery_UsesOnlyActiveOrder()
		{
			var builder = CreateBuilder();

			var oldOrder = new Order
			{
				Id = 1,
				OrderStatus = OrderStatus.DeliveryCanceled
			};
			oldOrder.OrderItems.Add(
				new TestOrderItem(
					oldOrder,
					new Nomenclature { Id = 1, Category = NomenclatureCategory.water },
					1m,
					100m,
					"line-old"));

			var newOrder = new Order
			{
				Id = 2,
				OrderStatus = OrderStatus.Accepted
			};
			newOrder.OrderItems.Add(
				new TestOrderItem(
					newOrder,
					new Nomenclature { Id = 1, Category = NomenclatureCategory.water },
					1m,
					100m,
					"line-new"));

			var onlineOrder = new OnlineOrderV2
			{
				Id = 100,
				Orders = new List<Order> { oldOrder, newOrder }
			};

			// перенос: действующий заказ принят, старый заказ в недовозе
			var state = builder.BuildState(onlineOrder);

			var line = Assert.Single(state.Lines);
			Assert.Equal("line-new", line.LineId);
			Assert.Equal(1m, line.Quantity);
			Assert.Equal(MindboxOrderLineStatus.Created, line.Status);
			Assert.Equal(MindboxOrderLineStatus.Created, state.Status);

			// правка нового заказа: попадание в маршрутный лист
			newOrder.OrderStatus = OrderStatus.OnTheWay;

			state = builder.BuildState(onlineOrder);

			line = Assert.Single(state.Lines);
			Assert.Equal("line-new", line.LineId);
			Assert.Equal(MindboxOrderLineStatus.OrderDelivering, line.Status);
			Assert.Equal(MindboxOrderLineStatus.OrderDelivering, state.Status);

			// доставка
			newOrder.OrderStatus = OrderStatus.Closed;

			state = builder.BuildState(onlineOrder);

			line = Assert.Single(state.Lines);
			Assert.Equal("line-new", line.LineId);
			Assert.Equal(MindboxOrderLineStatus.OrderCompleted, line.Status);
			Assert.Equal(MindboxOrderLineStatus.OrderCompleted, state.Status);
		}

		[Fact]
		public void BuildState_WhenOnePartCanceledAndOtherDelivered_UsesOnlyDeliveredOrder()
		{
			var builder = CreateBuilder();

			var canceledOrder = new Order
			{
				Id = 1,
				OrderStatus = OrderStatus.Canceled
			};
			canceledOrder.OrderItems.Add(new TestOrderItem(
				canceledOrder,
				new Nomenclature { Id = 1, Category = NomenclatureCategory.water },
				1m,
				100m,
				"line-canceled"));

			var deliveredOrder = new Order
			{
				Id = 2,
				OrderStatus = OrderStatus.Closed
			};
			deliveredOrder.OrderItems.Add(new TestOrderItem(
				deliveredOrder,
				new Nomenclature { Id = 1, Category = NomenclatureCategory.water },
				1m,
				100m,
				"line-delivered"));

			var onlineOrder = new OnlineOrderV2
			{
				Id = 100,
				Orders = new List<Order> { canceledOrder, deliveredOrder }
			};

			var state = builder.BuildState(onlineOrder);

			var line = Assert.Single(state.Lines);
			Assert.Equal("line-delivered", line.LineId);
			Assert.Equal(MindboxOrderLineStatus.OrderCompleted, line.Status);
			Assert.Equal(MindboxOrderLineStatus.OrderCompleted, state.Status);
		}
	}
}
