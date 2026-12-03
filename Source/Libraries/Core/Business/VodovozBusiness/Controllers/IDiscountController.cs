using System.Collections.Generic;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Controllers
{
	public interface IDiscountController
	{
		/// <summary>
		/// Проверка применимости скидки к позиции
		/// </summary>
		/// <param name="addingDiscount">Добавляемая скидка</param>
		/// <param name="saleItem">Продаваемая позиция</param>
		/// <returns>При успешном выполнении Result.Success, иначе Result.Failure с указанием проблемы</returns>
		Result IsApplicableDiscount(
			DiscountReasonBase addingDiscount,
			IApplicablePromotion saleItem
		);
		
		/// <summary>
		/// Расчет детализации скидки в деньгах по основаниям скидки, включая персональную скидку
		/// Подходит для случаев, когда надо раскрыть информацию по скидкам из заказа или онлайн заказа
		/// </summary>
		/// <param name="saleItem">Продаваемая позиция</param>
		/// <returns>Скидка в деньгах</returns>
		(decimal TotalDiscount, IDictionary<int, IDiscountNameAndAmount> DiscountDetails) CalculateTotalDiscountDetails(
			ICalculatingTotalMoneyDiscount saleItem
		);
		
		/// <summary>
		/// Расчет детализации скидки в деньгах по основаниям скидки, включая персональную скидку
		/// Подходит для случаев, когда надо раскрыть информацию по скидкам из заказа или онлайн заказа
		/// </summary>
		/// <param name="onlinePromoSet">Онлайн промонабор</param>
		/// <returns>Скидка в деньгах</returns>
		(decimal TotalDiscount, IDictionary<int, IDiscountNameAndAmount> DiscountDetails) CalculateTotalDiscountDetails(
			OnlineOrderPromoSet onlinePromoSet
		);
		
		/// <summary>
		/// Расчет детализации скидки в деньгах по основаниям скидки, включая персональную скидку
		/// Подходит для случаев, когда надо раскрыть информацию по скидкам из заказа или онлайн заказа
		/// </summary>
		/// <param name="promoSetItems">Товары из промонабора</param>
		/// <param name="orderItemsQueue">Позиции заказа с промонабором</param>
		/// <returns>Скидка в деньгах</returns>
		(decimal TotalDiscount, IDictionary<int, IDiscountNameAndAmount> DiscountDetails) CalculateTotalDiscountDetails(
			IEnumerable<PromotionalSetItem> promoSetItems,
			Queue<OrderItem> orderItemsQueue
		);

		/// <summary>
		/// Подсчет скидки в деньгах из основания скидки
		/// </summary>
		/// <param name="currentRawPrice">Стоимость товара/позиции</param>
		/// <param name="discountReason">Основание скидки</param>
		/// <param name="personalDiscount">Персональная скидка</param>
		/// <returns></returns>
		decimal CalculateMoneyDiscount(
			decimal currentRawPrice,
			DiscountReasonBase discountReason,
			PersonalDiscount personalDiscount
		);
	}
}
