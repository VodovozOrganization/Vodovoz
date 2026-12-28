using System;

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
	}
}
