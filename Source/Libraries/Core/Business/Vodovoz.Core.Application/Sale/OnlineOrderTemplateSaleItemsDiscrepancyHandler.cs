using System;
using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Service;
using Vodovoz.EntityRepositories.Goods;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Extensions;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Sale
{
	/// <summary>
	/// Обработчик расхождений в позициях на продажу шаблона.
	/// Во всех методах анализа расхождений возвращается true, если есть расхождение
	/// Иначе false
	/// </summary>
	public class OnlineOrderTemplateSaleItemsDiscrepancyHandler :
		OnlineOrderTemplateItemDiscrepancyHandlerBase,
		IOnlineOrderTemplateSaleItemsDiscrepancyHandler
	{
		private readonly IGoodsPriceCalculator _goodsPriceCalculator;
		private readonly IDiscountController _discountController;
		private readonly INomenclatureRepository _nomenclatureRepository;

		public OnlineOrderTemplateSaleItemsDiscrepancyHandler(
			IGoodsPriceCalculator goodsPriceCalculator,
			IDiscountController discountController,
			INomenclatureRepository nomenclatureRepository
			)
		{
			_goodsPriceCalculator = goodsPriceCalculator ?? throw new ArgumentNullException(nameof(goodsPriceCalculator));
			_discountController = discountController ?? throw new ArgumentNullException(nameof(discountController));
			_nomenclatureRepository = nomenclatureRepository ?? throw new ArgumentNullException(nameof(nomenclatureRepository));
		}
		
		public void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
			)
		{
			foreach(var saleItem in saleItems)
			{
				var priceChanged = false;
				var discountChanged = false;
				var discountReasonArchived = false;
				var nomenclatureUnavailable = false;
				
				priceChanged = AnalyzePrice(saleItems, saleItem, deliveryPoint, counterparty, hasPermissionsForAlternativePrice);
				(discountChanged, discountReasonArchived) = AnalyzeDiscounts(saleItem);
				nomenclatureUnavailable = AnalyzeNomenclature(uow, source, saleItem.Nomenclature);

				saleItem.Status = GetItemStatus(priceChanged, discountChanged, discountReasonArchived, nomenclatureUnavailable);
			}
		}
		
		public void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> allSaleItems,
			OnlineOrderTemplateSaleItem saleItem,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
		)
		{
			var priceChanged = false;
			var discountChanged = false;
			var discountReasonArchived = false;
			var nomenclatureUnavailable = false;
			
			priceChanged = AnalyzePrice(allSaleItems, saleItem, deliveryPoint, counterparty, hasPermissionsForAlternativePrice);
			(discountChanged, discountReasonArchived) = AnalyzeDiscounts(saleItem);
			nomenclatureUnavailable = AnalyzeNomenclature(uow, source, saleItem.Nomenclature);

			saleItem.Status = GetItemStatus(priceChanged, discountChanged, discountReasonArchived, nomenclatureUnavailable);
		}

		private bool AnalyzePrice(
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			OnlineOrderTemplateSaleItem saleItem,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice)
		{
			var currentPrice = _goodsPriceCalculator.CalculateItemPrice(
				saleItems,
				deliveryPoint,
				counterparty,
				saleItem,
				hasPermissionsForAlternativePrice
			);

			saleItem.CalculatedPrice = currentPrice.Price;
			return saleItem.CalculatedPrice != saleItem.Price;
		}

		private (bool discountChanged, bool discountReasonArchived) AnalyzeDiscounts(
			OnlineOrderTemplateSaleItem saleItem
			)
		{
			var totalMoneyDiscount = 0m;
			
			foreach(var discountReason in saleItem.DiscountReasons)
			{
				if(discountReason.IsArchive)
				{
					return (false, true);
				}
				
				totalMoneyDiscount += _discountController.CalculateMoneyDiscount(
					saleItem.CurrentRawPrice, discountReason, saleItem.PersonalDiscount);
			}

			if(totalMoneyDiscount != saleItem.MoneyDiscount)
			{
				return (true, false);
			}

			return (false, false);
		}

		private bool AnalyzeNomenclature(
			IUnitOfWork uow,
			Source source,
			Nomenclature saleItemNomenclature)
		{
			if(saleItemNomenclature.IsArchive)
			{
				return true;
			}
			
			return !_nomenclatureRepository.AvailableForSaleBySource(uow, saleItemNomenclature.Id, source.ToGoodsOnlineParameterType());
		}
	}
}
