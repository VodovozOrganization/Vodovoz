using System;
using System.Linq;
using System.Linq.Expressions;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Specifications;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Specifications.Sale
{
	public class OnlineOrderTemplateFreeDeliverySpecification : ExpressionSpecification<ITemplateSaleSource>
	{
		public OnlineOrderTemplateFreeDeliverySpecification(Expression<Func<ITemplateSaleSource, bool>> expression) : base(expression)
		{
		}

		/// <summary>
		/// Создание спецификации для онлайн заказа
		/// </summary>
		/// <param name="paidDeliveryId">Идентификатор платной доставки</param>
		/// <returns></returns>
		public static OnlineOrderTemplateFreeDeliverySpecification Create(int paidDeliveryId)
		{
			return new OnlineOrderTemplateFreeDeliverySpecification(x =>
				x.IsSelfDelivery
				|| x.SaleItems.Any(g => g.Nomenclature.Category == NomenclatureCategory.master)
				|| x.PromoSets.Any(onlinePromoSet =>
					onlinePromoSet.PromoSet.PromotionalSetItems.Any(item =>
						item.Nomenclature.Category == NomenclatureCategory.master))
				|| (x.DeliveryPoint != null && x.DeliveryPoint.AlwaysFreeDelivery)
				|| !x.SaleItems.Any(g => g.Nomenclature != null && g.Nomenclature.Id != paidDeliveryId));
		}
	}
}
