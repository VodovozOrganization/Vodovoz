using System;
using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Goods;
using Vodovoz.EntityRepositories.Orders;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Extensions;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Sale
{
	/// <summary>
	/// Обработчик расхождений в промонаборах шаблона.
	/// Во всех методах анализа расхождений возвращается true, если есть расхождение
	/// Иначе false
	/// </summary>
	public class OnlineOrderTemplatePromoSetsDiscrepancyHandler :
		OnlineOrderTemplateItemDiscrepancyHandlerBase,
		IOnlineOrderTemplatePromoSetsDiscrepancyHandler
	{
		private readonly IDiscountController _discountController;
		private readonly INomenclatureRepository _nomenclatureRepository;
		private readonly IPromotionalSetRepository _promoSetRepository;

		public OnlineOrderTemplatePromoSetsDiscrepancyHandler(
			IDiscountController discountController,
			INomenclatureRepository nomenclatureRepository,
			IPromotionalSetRepository promoSetRepository
			)
		{
			_discountController = discountController ?? throw new ArgumentNullException(nameof(discountController));
			_nomenclatureRepository = nomenclatureRepository ?? throw new ArgumentNullException(nameof(nomenclatureRepository));
			_promoSetRepository = promoSetRepository ?? throw new ArgumentNullException(nameof(promoSetRepository));
		}
		
		/// <inheritdoc/>
		public void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			bool hasPermissionsForAlternativePrice = false
			)
		{
			foreach(var templatePromoSet in promoSets)
			{
				AnalyzeItem(uow, source, hasPermissionsForAlternativePrice, templatePromoSet);
			}
		}
		
		/// <inheritdoc/>
		public void Analyze(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplatePromoSet promoSet,
			bool hasPermissionsForAlternativePrice = false
		)
		{
			AnalyzeItem(uow, source, hasPermissionsForAlternativePrice, promoSet);
		}

		private void AnalyzeItem(IUnitOfWork uow, Source source, bool hasPermissionsForAlternativePrice, OnlineOrderTemplatePromoSet templatePromoSet)
		{
			var priceChanged = false;
			var discountChanged = false;
			var discountReasonArchived = false;
			var positionUnavailable = false;
				
			priceChanged = AnalyzePrice(templatePromoSet, hasPermissionsForAlternativePrice);
			(discountChanged, discountReasonArchived) = AnalyzeDiscounts(templatePromoSet);
			positionUnavailable = AnalyzePromoSet(uow, source, templatePromoSet.PromoSet);

			templatePromoSet.Status = GetItemStatus(priceChanged, discountChanged, discountReasonArchived, positionUnavailable);
		}

		private bool AnalyzePrice(
			OnlineOrderTemplatePromoSet templatePromoSet,
			bool hasPermissionsForAlternativePrice)
		{
			var currentPrice = templatePromoSet.PromoSet.Sum(hasPermissionsForAlternativePrice);

			templatePromoSet.CalculatedPrice = currentPrice;
			return templatePromoSet.CalculatedPrice != templatePromoSet.Price;
		}

		private (bool discountChanged, bool discountReasonArchived) AnalyzeDiscounts(
			OnlineOrderTemplatePromoSet templatePromoSet
			)
		{
			var totalMoneyDiscount = 0m;
			
			foreach(var discountReason in templatePromoSet.DiscountReasons)
			{
				if(discountReason.IsArchive)
				{
					return (false, true);
				}
				
				totalMoneyDiscount += _discountController.CalculateMoneyDiscount(
					templatePromoSet.CurrentRawPrice, discountReason, templatePromoSet.PersonalDiscount);
			}

			//TODO-5698 проверить раскладку скидок, чтобы скидки самого промика сюда не попадали
			if(totalMoneyDiscount != templatePromoSet.MoneyDiscount)
			{
				return (true, false);
			}

			return (false, false);
		}

		private bool AnalyzePromoSet(
			IUnitOfWork uow,
			Source source,
			PromotionalSet promoSet)
		{
			if(promoSet.IsArchive)
			{
				return true;
			}

			if(!_promoSetRepository.AvailableForSaleBySource(uow, promoSet.Id, source.ToGoodsOnlineParameterType()))
			{
				return true;
			}
			
			foreach(var promoSetItem in promoSet.PromotionalSetItems)
			{
				if(!_nomenclatureRepository.AvailableForSaleBySource(uow, promoSetItem.Nomenclature.Id, source.ToGoodsOnlineParameterType()))
				{
					return true;
				}
			}

			return false;
		}
	}
}
