using NUnit.Framework;
using Vodovoz.Domain.Orders;

namespace VodovozBusinessTests.Domain.Orders
{
	[TestFixture]
	public class OrderActualGoodsTotalSumTests
	{
		private sealed class TestOrderItem : OrderItem
		{
			public void Configure(
				decimal price,
				decimal count,
				decimal? actualCount,
				decimal discountMoney,
				int bonusesWrittenOff)
			{
				Price = price;
				Count = count;
				ActualCount = actualCount;
				DiscountMoney = discountMoney;
				BonusesWrittenOff = bonusesWrittenOff;
			}
		}

		[Test(Description = "Долг по частично доставленной строке не уходит в минус из-за списанных бонусов")]
		public void ActualGoodsTotalSum_WhenPartialDeliveryBonusesExceedItemSum_ReturnsZero()
		{
			var order = new Order();
			var item = new TestOrderItem();
			item.Configure(100m, 6m, 1m, 0m, 120);
			order.OrderItems.Add(item);

			Assert.That(item.ActualSum, Is.EqualTo(0m));
			Assert.That(order.OrderPositiveSum, Is.EqualTo(0m));
			Assert.That(order.ActualGoodsTotalSum, Is.EqualTo(0m));
		}

		[Test(Description = "Для строки с фактическим количеством долг равен ограниченной снизу ActualSum")]
		public void ActualGoodsTotalSum_WhenPartialDelivery_ReturnsActualSum()
		{
			var order = new Order();
			var item = new TestOrderItem();
			item.Configure(100m, 6m, 3m, 0m, 50);
			order.OrderItems.Add(item);

			Assert.That(item.ActualSum, Is.EqualTo(250m));
			Assert.That(order.ActualGoodsTotalSum, Is.EqualTo(250m));
		}

		[Test(Description = "При незаполненном факте строка не попадает в ActualGoodsTotalSum")]
		public void ActualGoodsTotalSum_WhenActualCountIsNull_ReturnsZero()
		{
			var order = new Order();
			var item = new TestOrderItem();
			item.Configure(100m, 6m, null, 10m, 120);
			order.OrderItems.Add(item);

			Assert.That(item.ActualSum, Is.EqualTo(470m));
			Assert.That(order.ActualGoodsTotalSum, Is.EqualTo(0m));
		}

		[Test(Description = "При нулевом факте долг по строке равен нулю")]
		public void ActualGoodsTotalSum_WhenActualCountIsZero_ReturnsZero()
		{
			var order = new Order();
			var item = new TestOrderItem();
			item.Configure(100m, 6m, 0m, 10m, 120);
			order.OrderItems.Add(item);

			Assert.That(item.ActualSum, Is.EqualTo(0m));
			Assert.That(order.ActualGoodsTotalSum, Is.EqualTo(0m));
		}
	}
}
