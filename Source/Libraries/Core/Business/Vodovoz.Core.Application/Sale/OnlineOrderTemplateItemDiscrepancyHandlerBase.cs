using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrderTemplateItemDiscrepancyHandlerBase
	{
		protected OnlineOrderTemplateItemStatus GetItemStatus(
			bool priceChanged,
			bool discountChanged,
			bool discountReasonArchived,
			bool positionUnavailable
		)
		{
			if(!priceChanged
				&& !discountChanged
				&& !discountReasonArchived
				&& !positionUnavailable)
			{
				return OnlineOrderTemplateItemStatus.Ok;
			}

			if(priceChanged
				&& !discountChanged
				&& !discountReasonArchived
				&& !positionUnavailable
			)
			{
				return OnlineOrderTemplateItemStatus.PriceChanged;
			}

			if(priceChanged
				&& discountChanged
				&& !discountReasonArchived
				&& !positionUnavailable
			)
			{
				return OnlineOrderTemplateItemStatus.PriceChanged | OnlineOrderTemplateItemStatus.DiscountChanged;
			}

			if(priceChanged
				&& discountChanged
				&& discountReasonArchived
				&& !positionUnavailable)
			{
				return OnlineOrderTemplateItemStatus.PriceChanged
					| OnlineOrderTemplateItemStatus.DiscountChanged
					| OnlineOrderTemplateItemStatus.DiscountReasonArchived;
			}

			return OnlineOrderTemplateItemStatus.Ok;
		}
	}
}
