using VodovozBusiness.Controllers;

namespace Vodovoz.Core.Application.Sale
{
	public class TemplateSaleItemHandler : SaleItemHandler
	{
		public TemplateSaleItemHandler(
			ISaleDiscountController discountController
			)
			: base(discountController)
		{
		}
	}
}
