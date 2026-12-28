using System.Collections.Generic;
using Vodovoz.Core.Domain.Interfaces.Common;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Core.Domain.Results;

namespace CustomerOrdersApi.Library.V8.Dto.Orders.Promotions.Discounts
{
	/// <summary>
	/// Данные по применению промокода
	/// </summary>
	public class AppliedPromoCodeDto : SaleItemPromotionDto
	{
		/// <summary>
		/// Создаёт результат применения промокода с сообщением
		/// </summary>
		/// <param name="message">Сообщение</param>
		public AppliedPromoCodeDto(string message) : base(message)
		{
		}

		/// <summary>
		/// Создаёт результат применения промокода для позиций заказа
		/// </summary>
		/// <param name="saleItems">Позиции заказа с детализацией скидок</param>
		/// <param name="warning">Предупреждение</param>
		public AppliedPromoCodeDto(IEnumerable<IOrderedCartItemWithDiscountDetails> saleItems, IInfoMessage warning = null)
			: base(saleItems, warning)
		{
		}

		/// <summary>
		/// Создаёт результат применения промокода с ошибкой
		/// </summary>
		/// <param name="error">Ошибка применения</param>
		public static ISaleItemPromotion CreateError(Error error) => new AppliedPromoCodeDto(error.Message);
		/// <summary>
		/// Создаёт результат применения промокода для позиций заказа
		/// </summary>
		/// <param name="saleItems">Позиции заказа с детализацией скидок</param>
		/// <param name="warning">Предупреждение</param>
		public static ISaleItemPromotion Create(IEnumerable<IOrderedCartItemWithDiscountDetails> saleItems, IInfoMessage warning = null) =>
			new AppliedPromoCodeDto(saleItems, warning);
	}
}
