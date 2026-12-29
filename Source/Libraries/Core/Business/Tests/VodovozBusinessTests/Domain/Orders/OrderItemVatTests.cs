using System;
using NSubstitute;
using NUnit.Framework;
using QS.Extensions.Observable.Collections.List;
using Vodovoz.Core.Domain.Cash;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Organizations;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusinessTests.Domain.Orders
{
	[TestFixture]
	public class OrderItemVatTests
	{
		private IOrderSaleHandler _saleHandler;

		[SetUp]
		public void Init()
		{
			_saleHandler = Substitute.For<IOrderSaleHandler>();
		}

		private sealed class TestOrder : Order
		{
			public void SetDeliveryDate(DateTime? deliveryDate)
			{
				DeliveryDate = deliveryDate;
			}
		}

		[Test(Description = "НДС рассчитывается по собственному заказу строки и пересчитывается после записи бонусов")]
		public void CalculateVATType_UsesOrderItemOrder_AndRecalculatesAfterBonusesWrittenOff()
		{
			// arrange
			var deliveryDate = new DateTime(2026, 12, 20);
			var vatRate = new VatRate { VatRateValue = 22m };
			var nomenclature = new Nomenclature
			{
				VatRateVersions = new ObservableList<VatRateVersion>
				{
					new VatRateVersion
					{
						StartDate = new DateTime(2020, 1, 1),
						VatRate = vatRate
					}
				}
			};
			var organization = new Organization { IsUsnMode = false };
			var order = new TestOrder
			{
				Contract = new CounterpartyContract { Organization = organization }
			};
			order.SetDeliveryDate(deliveryDate);

			var testedOrderItem = OrderItem.CreateForSaleWithDiscount(
				_saleHandler,
				order,
				NewOrderSaleItem.Create(
					nomenclature,
					1,
					(SaleItemPriceType.General, 1000m),
					0m));

			((IPrice)testedOrderItem).Price = 1000m;

			// act
			testedOrderItem.CalculateVATType();

			// assert
			Assert.That(testedOrderItem.Order, Is.SameAs(order));
			Assert.That(testedOrderItem.ValueAddedTax, Is.EqualTo(0.22m));
			Assert.That(testedOrderItem.IncludeNDS, Is.EqualTo(180.33m));

			// act: запись бонусов должна пересчитать НДС через переопределение RecalculateVAT
			testedOrderItem.BonusesWrittenOff = 200;

			// assert
			Assert.That(testedOrderItem.ActualSum, Is.EqualTo(800m));
			Assert.That(testedOrderItem.IncludeNDS, Is.EqualTo(144.26m));
		}
	}
}
