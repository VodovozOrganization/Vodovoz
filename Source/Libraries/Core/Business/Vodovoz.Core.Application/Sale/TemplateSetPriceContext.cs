using System;
using Vodovoz.Core.Application.Common;
using Vodovoz.Core.Domain.Common;
using Vodovoz.Core.Domain.Sale;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class TemplateSetPriceContext
	{
		protected TemplateSetPriceContext(
			ISaleItem saleItem,
			(SaleItemPriceType PriceType, decimal Price) priceData,
			ISaleSource saleSource,
			bool hasPermissionsForAlternativePrice = false
			)
		{
			SaleItem = saleItem
				?? throw new ArgumentNullException(
					nameof(saleItem),
					$"Позиция на продажу в {nameof(TemplateSetPriceContext)} не может быть null");
			
			PriceData = priceData;

			SaleSource = saleSource
				?? throw new ArgumentNullException(
					nameof(saleSource),
					$"Данные источника продажи в {nameof(TemplateSetPriceContext)} не могут быть null");
		}

		public (SaleItemPriceType PriceType, decimal Price) PriceData { get; }
		public ISaleItem SaleItem { get; }
		public ISaleSource SaleSource { get; }

		public static IDataContext CreateDataContext(
			ISaleItem saleItem,
			(SaleItemPriceType PriceType, decimal Price) priceData,
			OnlineOrderTemplateSaleSource saleSource,
			bool hasPermissionsForAlternativePrice = false
			) =>
			DataContext.Create(Create(saleItem, priceData, saleSource, hasPermissionsForAlternativePrice));

		public static TemplateSetPriceContext Create(
			ISaleItem saleItem,
			(SaleItemPriceType PriceType, decimal Price) priceData,
			OnlineOrderTemplateSaleSource saleSource,
			bool hasPermissionsForAlternativePrice = false
		) =>
			new TemplateSetPriceContext(saleItem, priceData, saleSource, hasPermissionsForAlternativePrice);
	}
}
