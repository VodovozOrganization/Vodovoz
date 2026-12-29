using System.Linq;
using NUnit.Framework;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;

namespace VodovozBusinessTests.Domain.Orders
{
	[TestFixture]
	public class OrderItemDiscountDistributionTests
	{
		private sealed class TestOrderItem : OrderItem
		{
			public void Configure(decimal price, decimal count, decimal discountMoney, int bonusesWrittenOff)
			{
				Price = price;
				Count = count;
				DiscountMoney = discountMoney;
				BonusesWrittenOff = bonusesWrittenOff;
			}
		}

		[Test(Description = "Скидка по единицам распределяется в целых копейках и в сумме равна исходной скидке")]
		public void GetDiscountMoneyWithBonusesBySingleItems_For14ItemsAnd5Bonuses_PreservesTotal()
		{
			var item = new TestOrderItem();
			item.Configure(100m, 14m, 0m, 5);

			var discounts = item.GetDiscountMoneyWithBonusesBySingleItems();

			Assert.That(discounts.Count, Is.EqualTo(14));
			Assert.That(discounts.Sum(), Is.EqualTo(5m));
			Assert.That(discounts.All(discount => discount >= 0m && discount <= 100m), Is.True);
			Assert.That(discounts.All(discount => discount == decimal.Round(discount, 2)), Is.True);
		}

		[Test(Description = "Доля скидки на единицу не превышает цену единицы")]
		public void GetDiscountMoneyWithBonusesBySingleItems_WhenDiscountExceedsPrice_ClampsToPrice()
		{
			var item = new TestOrderItem();
			item.Configure(1m, 2m, 0m, 3);

			var discounts = item.GetDiscountMoneyWithBonusesBySingleItems();

			Assert.That(discounts.Count, Is.EqualTo(2));
			Assert.That(discounts.Sum(), Is.EqualTo(2m));
			Assert.That(discounts.All(discount => discount <= 1m), Is.True);
		}

		[Test(Description = "Сумма скидки и бонусов распределяется без потерь и превышения цены")]
		public void GetDiscountMoneyWithBonusesBySingleItems_WithDiscountAndBonuses_PreservesTotal()
		{
			var item = new TestOrderItem();
			item.Configure(100m, 3m, 20m, 50);

			var discounts = item.GetDiscountMoneyWithBonusesBySingleItems();

			Assert.That(discounts.Count, Is.EqualTo(3));
			Assert.That(discounts.Sum(), Is.EqualTo(70m));
			Assert.That(discounts.All(discount => discount <= 100m), Is.True);
		}
	}
}
