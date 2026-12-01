using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Tools.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrderTemplateStateKey : DeliveryDateComparerDeliveryPrice
	{
		public void Initialize(OnlineOrderTemplateSaleSource templateSaleSource, DateTime? deliveryDate)
		{
			DeliveryDate = deliveryDate;
			CalculateAllWaterCount(templateSaleSource);
			
			Initialized = true;
		}
		
		private void CalculateAllWaterCount(OnlineOrderTemplateSaleSource templateSaleSource)
		{
			ResetCounts();
			CalculateSaleItemsWaterCount(templateSaleSource.SaleItems);
			CalculatePromoSetsWaterCount(templateSaleSource.PromoSets);
		}

		private void CalculateSaleItemsWaterCount(IEnumerable<ISaleItem> saleItems)
		{
			var water = saleItems
				.Where(
					x => x.PromoSet == null
						&& !x.DiscountReasons.Any(r => r.IsPresent)
						&& x.Nomenclature is { Category: NomenclatureCategory.water })
				.ToList();

			foreach(var item in water)
			{
				CalculateWaterCount(item);
			}
		}

		private void CalculatePromoSetsWaterCount(IEnumerable<OnlineOrderTemplatePromoSet> promoSets)
		{
			var promo = promoSets
				.Where(
					x => !x.DiscountReasons.Any(r => r.IsPresent))
				.ToList();
			
			foreach(var templatePromo in promo)
			{
				var currentPromoSet = templatePromo.PromoSet;
				
				if(currentPromoSet is null)
				{
					continue;
				}
				
				for(var i = 0; i < templatePromo.Count; i++)
				{
					if(currentPromoSet.BottlesCountForCalculatingDeliveryPrice.HasValue)
					{
						NotDisposableWater19LCount += currentPromoSet.BottlesCountForCalculatingDeliveryPrice.Value;
						continue;
					}

					foreach(var promoSetItem in currentPromoSet.PromotionalSetItems)
					{
						if(promoSetItem.Nomenclature.Category != NomenclatureCategory.water)
						{
							continue;
						}
						
						CalculateWaterCount(NewSaleItem.Create(promoSetItem.Nomenclature, promoSetItem.Count));
					}
				}
			}
		}
	}
}
