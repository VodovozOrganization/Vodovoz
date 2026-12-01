using System;
using Vodovoz.Core.Application.Sale;
using Vodovoz.Core.Domain.Interfaces.Orders;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Errors.Clients;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Specifications.Sale;

namespace Vodovoz.Core.Application.Orders.Delivery
{
	public class OnlineOrderTemplateDeliveryPriceGetter : IDeliveryPriceGetter<OnlineOrderTemplateDeliveryPriceContext>
	{
		private readonly OnlineOrderTemplateStateKey _templateStateKey;
		private readonly int _paidDeliveryId;

		public OnlineOrderTemplateDeliveryPriceGetter(
			INomenclatureSettings nomenclatureSettings,
			OnlineOrderTemplateStateKey templateStateKey
			)
		{
			_templateStateKey = templateStateKey ?? throw new ArgumentNullException(nameof(templateStateKey));
			_paidDeliveryId =
				(nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings)))
				.PaidDeliveryNomenclatureId;
		}
		
		public Result<decimal> GetDeliveryPrice(IDeliveryPriceGetterContext<OnlineOrderTemplateDeliveryPriceContext> context)
		{
			var template = context.Data.TemplateSaleSource;
			var isDeliveryForFree = IsFreeDelivery(template);

			if(isDeliveryForFree)
			{
				return Result.Success(0m);
			}
			
			var district = template.DeliveryPoint?.District;

			if(district is null)
			{
				return Result.Failure<decimal>(DeliveryPointErrors.CouldNotCalculateDeliveryBecauseDistrictNotFound(template.DeliveryPoint?.Id));
			}
			
			_templateStateKey.Initialize(template, template.DeliveryDate);
			var price = district.GetDeliveryPrice(_templateStateKey, 0m);
			return Result.Success(price);
		}

		private bool IsFreeDelivery(OnlineOrderTemplateSaleSource templateSource)
		{
			return OnlineOrderTemplateFreeDeliverySpecification
				.Create(_paidDeliveryId)
				.IsSatisfiedBy(templateSource);
		}
	}
}
