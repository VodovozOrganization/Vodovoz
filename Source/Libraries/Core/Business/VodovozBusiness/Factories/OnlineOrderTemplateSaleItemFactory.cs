using System;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Factories
{
	/// <inheritdoc/>
	public class OnlineOrderTemplateSaleItemFactory : IOnlineOrderTemplateSaleItemFactory
	{
		/// <inheritdoc/>
		public OnlineOrderTemplateSaleItem Create(object source, NewSaleItem newSaleItem)
		{
			if(!(source is ITemplateSaleSource template))
			{
				throw new InvalidOperationException($"Источник добавления позиции на продажу должен реализовывать {nameof(ITemplateSaleSource)}");
			}

			return OnlineOrderTemplateSaleItem.Create(template.Id, newSaleItem);
		}

		ISaleItem ISaleItemFactory.Create(object source, NewSaleItem newSaleItem)
		{
			return Create(source, newSaleItem);
		}
	}
}
