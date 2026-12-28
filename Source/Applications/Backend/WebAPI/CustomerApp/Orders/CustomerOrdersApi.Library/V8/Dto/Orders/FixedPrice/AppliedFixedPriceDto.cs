using System.Collections.Generic;
using CustomerOrdersApi.Library.V8.Dto.Orders.Promotions;
using Vodovoz.Core.Domain.Interfaces.Common;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Core.Domain.Results;

namespace CustomerOrdersApi.Library.V8.Dto.Orders.FixedPrice
{
	/// <summary>
	/// Данные по применению фиксы
	/// </summary>
	public class AppliedFixedPriceDto : SaleItemPromotionDto
	{
		protected AppliedFixedPriceDto(string message) : base(message)
		{
		}

		protected AppliedFixedPriceDto(IEnumerable<IOrderedCartItemWithDiscountDetails> saleItems, IInfoMessage warning = null)
			: base(saleItems, warning)
		{
		}

		/// <summary>
		/// Создаёт результат применения фиксированной цены с ошибкой
		/// </summary>
		/// <param name="error">Ошибка применения</param>
		public static ISaleItemPromotion CreateError(Error error) => new AppliedFixedPriceDto(error.Message);
		/// <summary>
		/// Создаёт результат применения фиксированной цены для позиций заказа
		/// </summary>
		/// <param name="saleItems">Позиции заказа с детализацией скидок</param>
		/// <param name="warning">Предупреждение</param>
		public static ISaleItemPromotion Create(IEnumerable<IOrderedCartItemWithDiscountDetails> saleItems, IInfoMessage warning = null) =>
			new AppliedFixedPriceDto(saleItems, warning);
	}
}
