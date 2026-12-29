using System;
using System.Collections.Generic;

namespace Vodovoz.Core.Domain.Orders
{
	public static class OrderItemEntityExtensions
	{
		/// <summary>
		/// Возвращает скидку в деньгах с учётом списанных бонусов
		/// </summary>
		/// <param name="orderItem">Строка заказа</param>
		/// <param name="count">Количество, к которому применяется скидка</param>
		/// <returns>Скидка в деньгах, не превышающая стоимость позиции</returns>
		public static decimal GetDiscountMoneyWithBonuses(this OrderItemEntity orderItem, decimal count)
		{
			if(orderItem is null)
			{
				throw new ArgumentNullException(nameof(orderItem));
			}

			var bonusesWrittenOff = count > 0 && orderItem is IOrderItemWithBonuses orderItemWithBonuses
				? orderItemWithBonuses.BonusesWrittenOff
				: 0;
			var discountMoney = Math.Round(orderItem.DiscountMoney + bonusesWrittenOff, 2);
			var maxDiscount = Math.Round(orderItem.Price * count, 2);

			if(maxDiscount < 0)
			{
				maxDiscount = 0;
			}

			return Math.Min(Math.Max(discountMoney, 0), maxDiscount);
		}

		/// <summary>
		/// Распределяет скидку с учётом списанных бонусов по единицам товара в целых копейках
		/// </summary>
		/// <param name="orderItem">Строка заказа</param>
		/// <returns>Скидка на каждую единицу товара</returns>
		public static IReadOnlyList<decimal> GetDiscountMoneyWithBonusesBySingleItems(this OrderItemEntity orderItem)
		{
			if(orderItem is null)
			{
				throw new ArgumentNullException(nameof(orderItem));
			}

			var itemsCount = (int)orderItem.Count;

			if(itemsCount <= 0)
			{
				return Array.Empty<decimal>();
			}

			var totalDiscount = orderItem.GetDiscountMoneyWithBonuses(orderItem.Count);
			var pricePerItem = Math.Max(0m, Math.Round(orderItem.Price, 2));
			var totalDiscountKopecks = (int)Math.Round(totalDiscount * 100m, MidpointRounding.AwayFromZero);
			var maxDiscountKopecksPerItem = (int)Math.Floor(pricePerItem * 100m);
			var maxTotalDiscountKopecks = maxDiscountKopecksPerItem * itemsCount;

			if(totalDiscountKopecks > maxTotalDiscountKopecks)
			{
				totalDiscountKopecks = maxTotalDiscountKopecks;
			}

			var baseDiscountKopecks = totalDiscountKopecks / itemsCount;
			var remainderKopecks = totalDiscountKopecks % itemsCount;
			var discounts = new decimal[itemsCount];

			for(var i = 0; i < itemsCount; i++)
			{
				var discountKopecks = baseDiscountKopecks + (i < remainderKopecks ? 1 : 0);
				discounts[i] = discountKopecks / 100m;
			}

			return discounts;
		}
	}
}
