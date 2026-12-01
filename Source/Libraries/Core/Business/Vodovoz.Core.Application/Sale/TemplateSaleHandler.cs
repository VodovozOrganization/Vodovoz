using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using QS.Dialog;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Service;
using Vodovoz.EntityRepositories.Delivery;
using Vodovoz.EntityRepositories.Goods;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Domain.Service;
using VodovozBusiness.Errors.Sale;
using VodovozBusiness.Extensions;
using VodovozBusiness.Factories;
using VodovozBusiness.Services.Sale;
using VodovozBusiness.Specifications.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class TemplateSaleHandler : SaleHandler, ITemplateSaleHandler
	{
		public TemplateSaleHandler(
			TemplateSaleItemHandler saleItemHandler,
			IGoodsPriceCalculator goodsPriceCalculator,
			IDeliveryPriceService deliveryPriceService,
			IFixedPriceGetter fixedPriceGetter,
			IDeliveryRepository deliveryRepository,
			INomenclatureSettings nomenclatureSettings,
			INomenclatureRepository nomenclatureRepository,
			IAddNomenclatureToSaleValidatorFactory addNomenclatureToSaleValidatorFactory,
			IAddPromoSetValidatorFactory addPromoSetValidatorFactory,
			ISaleItemFactory saleItemFactory
			)
			: base(
				saleItemHandler,
				goodsPriceCalculator,
				deliveryPriceService,
				fixedPriceGetter,
				deliveryRepository,
				nomenclatureSettings,
				nomenclatureRepository,
				addNomenclatureToSaleValidatorFactory,
				addPromoSetValidatorFactory,
				saleItemFactory
				)
		{
		}
		
		public virtual bool SetCount(
			ISaleSource saleSource,
			ISaleItem saleItem,
			decimal count
			)
		{
			if(!SaleItemHandler.SetCount(saleItem, count))
			{
				return false;
			}

			Recalculate(saleSource);
			var discountItem = saleItem.ToApplyDiscountReasonItem();
			RecalculateDiscounts(CommonRecalculateDiscount.CreateDataContext(discountItem));
			return true;
		}
		
		protected virtual void Recalculate(ISaleSource saleSource)
		{
			RecalculateItemsPrice(saleSource);
		}
		
		protected virtual void RecalculateItemsPrice(ISaleSource saleSource)
		{
			foreach(var saleItem in saleSource.SaleItems.ToList())
			{
				if(saleItem.Nomenclature.Category == NomenclatureCategory.water)
				{
					RecalculatePrice(saleSource, saleItem);
				}
			}
		}
		
		protected virtual void RecalculatePrice(ISaleSource saleSource, ISaleItem saleItem)
		{
			if(saleItem.IsUserPrice || saleItem.PromoSet != null)
			{
				return;
			}

			SetPrice(
				saleSource,
				saleItem,
				GoodsPriceCalculator.CalculateItemPrice(
					saleSource.SaleItems,
					saleSource.DeliveryPoint,
					saleSource.Counterparty,
					saleItem,
					saleSource.HasPermissionsForAlternativePrice
				)
			);
		}

		public virtual void SetPrice(
			ISaleSource saleSource,
			ISaleItem saleItem,
			(SaleItemPriceType PriceType, decimal Price) priceData
			)
		{
			var discountItem = CalculatePriceAndUpdateType(saleSource, saleItem, priceData);

			SaleItemHandler.SetPrice(
				CommonRecalculateDiscount.CreateDataContext(discountItem),
				priceData.Price);
		}
		
		public virtual void SetPriceForNewSaleItem(
			ISaleSource saleSource,
			ISaleItem newItem,
			(SaleItemPriceType PriceType, decimal Price) priceData
		)
		{
			var discountItem = CalculatePriceAndUpdateType(saleSource, newItem, priceData);

			SaleItemHandler.SetPriceForNewSaleItem(
				CommonRecalculateDiscount.CreateDataContext(discountItem),
				priceData.Price);
		}

		public void TrySetMasterCallNomenclaturePrice(
			IUnitOfWork unitOfWork,
			ISaleSource saleSource
			)
		{
			var masterCallOrderItem = saleSource.SaleItems
				.FirstOrDefault(x => x.Nomenclature.Id == NomenclatureSettings.MasterCallNomenclatureId);

			if(masterCallOrderItem is null)
			{
				return;
			}

			if(masterCallOrderItem.IsUserPrice)
			{
				return;
			}

			var deliveryPoint = saleSource.DeliveryPoint;
			var deliveryDate = saleSource.DeliveryDate;

			if(deliveryPoint is null || !deliveryDate.HasValue)
			{
				SetPrice(saleSource, masterCallOrderItem, masterCallOrderItem.Nomenclature.GetPrice(1));
				return;
			}

			var serviceDistrict = DeliveryRepository.GetServiceDistrictByCoordinates(
				unitOfWork,
				deliveryPoint.Latitude.Value,
				deliveryPoint.Longitude.Value);

			if(serviceDistrict is null)
			{
				SetPrice(saleSource, masterCallOrderItem, masterCallOrderItem.Nomenclature.GetPrice(1));
				return;
			}

			decimal price = 0;

			if(saleSource.SaleItems.Any(x => x.Nomenclature.MasterServiceType ==  MasterServiceType.Cleaning))
			{
				price = GoodsPriceCalculator.GetMasterServiceTypePrice(serviceDistrict, MasterServiceType.Cleaning, deliveryDate);
			}
			else if(saleSource.SaleItems.Any(x => x.Nomenclature.MasterServiceType == MasterServiceType.Repair))
			{
				price = GoodsPriceCalculator.GetMasterServiceTypePrice(serviceDistrict, MasterServiceType.Repair, deliveryDate);
			}

			SetPrice(saleSource, masterCallOrderItem, (SaleItemPriceType.General, price));
		}
		
		private IApplyDiscountReasonItem CalculatePriceAndUpdateType(
			ISaleSource saleSource,
			ISaleItem newItem,
			(SaleItemPriceType PriceType, decimal Price) priceData)
		{
			var priceByTotalCount = GoodsPriceCalculator
				.CalculateItemPrice(
					saleSource.SaleItems,
					saleSource.DeliveryPoint,
					saleSource.Counterparty,
					newItem,
					saleSource.HasPermissionsForAlternativePrice);
			
			var discountItem = newItem.ToApplyDiscountReasonItem();
			UpdatePriceType(newItem, priceData, priceByTotalCount, SaleItemSpecification.Create(priceByTotalCount));
			return discountItem;
		}

		#region Работа с товарами
		
		public virtual Result TryAddPromoSet(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			IInteractiveService interactiveService,
			PromotionalSet proSet)
		{
			var addPromoValidationResult = AddPromoSetValidator
				.CanAddPromotionalSet(uow, saleSource, proSet);

			if(addPromoValidationResult.IsSuccess && !string.IsNullOrWhiteSpace(addPromoValidationResult.Value))
			{
				if(!interactiveService.Question(addPromoValidationResult.Value))
				{
					return Result.Success();
				}
			}
			else if(addPromoValidationResult.IsFailure)
			{
				return addPromoValidationResult;
			}
			
			if(saleSource.PromoSets.Any(x => x.PromoSet.Id == proSet.Id))
			{
				return Result.Failure(OnlineOrderTemplateErrors.CantAddPromoSetTwice);
			}

			return ActivatePromotionalSet(uow, saleSource, proSet);
		}
		
		public void TryAddFreeRentPackages(
			ITemplateSaleSource saleSource,
			IEnumerable<FreeRentPackage> rentPackages
			)
		{
			foreach(var rentPackage in rentPackages)
			{
				TryAddFreeRentPackage(saleSource, rentPackage);
			}
		}

		public void TryAddFreeRentPackage(
			ITemplateSaleSource saleSource,
			FreeRentPackage rentPackage
			)
		{
			var foundPackage = saleSource.FreeRentPackages
				.FirstOrDefault(x => x.FreeRentPackage.Id == rentPackage.Id);

			if(foundPackage != null)
			{
				return;
			}
			
			var templateFreeRentPackage = OnlineOrderTemplateFreeRentPackage.Create(saleSource.Id, 1, rentPackage.Deposit, rentPackage);
			(saleSource.FreeRentPackages as IList).Add(templateFreeRentPackage);
		}

		protected virtual Result ActivatePromotionalSet(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			PromotionalSet proSet
			)
		{
			return AddPromoSet(uow, saleSource, proSet);
		}
		
		protected virtual Result AddPromoSet(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			PromotionalSet proSet
			)
		{
			if(proSet is { IsArchive: false } && proSet.PromotionalSetItems.Any())
			{
				var templatePromoSet = OnlineOrderTemplatePromoSet.Create(saleSource.Id, 1, proSet.Sum(), proSet, null);
				(saleSource.PromoSets as IList).Add(templatePromoSet);
				
				return UpdateDeliveryCost(uow, saleSource);
			}
			
			return Result.Success();
		}
		
		public virtual Result TryAddNomenclature(
			IUnitOfWork uow,
			ISaleSource saleSource,
			Nomenclature nomenclature,
			decimal count = 0,
			decimal discount = 0,
			IEnumerable<DiscountReasonBase> discountReasons = null
			)
		{
			var canAddNomenclatureResult = AddNomenclatureToSaleValidator
				.CanAddNomenclature(nomenclature, saleSource);

			if(canAddNomenclatureResult.IsFailure)
			{
				return canAddNomenclatureResult;
			}

			AddNomenclature(
				uow,
				saleSource,
				NewSaleItem.Create(
					nomenclature,
					count,
					priceData: default,
					discount,
					false,
					discountReasons: discountReasons
				)
			);

			return Result.Success();
		}

		public virtual void AddNomenclature(
			IUnitOfWork uow,
			ISaleSource saleSource,
			NewSaleItem newSaleItem
		)
		{
			switch(newSaleItem.Nomenclature.Category)
			{
				case NomenclatureCategory.water:
					AddWaterForSale(uow, saleSource, newSaleItem);
					break;
				case NomenclatureCategory.master:
					AddMasterNomenclature(uow, saleSource, newSaleItem);
					break;
				default:
					var canApplyAlternativePrice = saleSource.HasPermissionsForAlternativePrice
						&& newSaleItem.Nomenclature.AlternativeNomenclaturePrices.Any(x => x.MinCount <= newSaleItem.Count);

					newSaleItem.PriceData = newSaleItem.Nomenclature.GetPrice(1, canApplyAlternativePrice);

					var saleItem = SaleItemFactory.Create(
						saleSource,
						newSaleItem);

					var acceptableCategories = NomenclatureEntity.GetCategoriesForSale();
					if(saleItem?.Nomenclature == null
						|| !acceptableCategories.Contains(saleItem.Nomenclature.Category))
					{
						return;
					}

					AddSaleItem(uow, saleSource, saleItem, newSaleItem.PriceData);
					break;
			}
		}
		
		public virtual void AddWaterForSale(
			IUnitOfWork uow,
			ISaleSource saleSource,
			NewSaleItem newSaleItem
			)
		{
			if(newSaleItem.Nomenclature.Category != NomenclatureCategory.water
				&& !newSaleItem.Nomenclature.IsDisposableTare)
			{
				return;
			}

			if(newSaleItem.Discount > 0
				&& (newSaleItem.DiscountReasons is null || !newSaleItem.DiscountReasons.Any())
				&& newSaleItem.PromoSet is null)
			{
				throw new ArgumentException("Требуется указать причину скидки (reason), если она (discount) больше 0!");
			}

			newSaleItem.PriceData = GoodsPriceCalculator.CalculateItemPrice(
				saleSource.SaleItems,
				saleSource.DeliveryPoint,
				saleSource.Counterparty,
				newSaleItem,
				saleSource.HasPermissionsForAlternativePrice
			);
			
			var saleItem = SaleItemFactory.Create(saleSource, newSaleItem);
			AddSaleItem(uow, saleSource, saleItem, newSaleItem.PriceData);
		}

		public virtual void AddMasterNomenclature(
			IUnitOfWork uow,
			ISaleSource saleSource,
			NewSaleItem newSaleItem,
			int quantityOfFollowingNomenclatures = 0)
		{
			var nomenclature = newSaleItem.Nomenclature;
			
			if(nomenclature.Category != NomenclatureCategory.master)
			{
				return;
			}

			var canApplyAlternativePrice = saleSource.HasPermissionsForAlternativePrice
				&& nomenclature.AlternativeNomenclaturePrices.Any(x => x.MinCount <= newSaleItem.Count);
			
			newSaleItem.PriceData = newSaleItem.Nomenclature.GetPrice(1, canApplyAlternativePrice);
			var saleItem = SaleItemFactory.Create(saleSource, newSaleItem);

			AddSaleItem(uow, saleSource, saleItem, newSaleItem.PriceData);

			if(quantityOfFollowingNomenclatures > 0)
			{
				var followingNomenclature = NomenclatureRepository.GetNomenclatureToAddWithMaster(uow);
				if(!saleSource.SaleItems.Any(i => i.Nomenclature.Id == followingNomenclature.Id))
				{
					AddAnyGoodsNomenclatureForSale(
						uow,
						saleSource,
						followingNomenclature,
						1);
				}
			}
		}
		
		protected virtual void AddAnyGoodsNomenclatureForSale(
			IUnitOfWork uow,
			ISaleSource saleSource,
			Nomenclature nomenclature,
			int? cnt = null)
		{
			var acceptableCategories = NomenclatureEntity.GetCategoriesForSale();
			if(!acceptableCategories.Contains(nomenclature.Category))
			{
				return;
			}

			var count = nomenclature.Category is NomenclatureCategory.service or NomenclatureCategory.deposit ? 1 : 0;

			if(cnt.HasValue)
			{
				count = cnt.Value;
			}

			var canApplyAlternativePrice = saleSource.HasPermissionsForAlternativePrice
				&& nomenclature.AlternativeNomenclaturePrices.Any(x => x.MinCount <= count);

			var newSaleItemData = NewSaleItem.Create(nomenclature, count, nomenclature.GetPrice(1, canApplyAlternativePrice));
			var newSaleItem = SaleItemFactory.Create(saleSource, newSaleItemData);

			AddSaleItem(uow, saleSource, newSaleItem, newSaleItemData.PriceData);
		}

		public virtual void AddSaleItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			ISaleItem newSaleItem,
			(SaleItemPriceType PriceType, decimal Price) priceData
		)
		{
			var saleItems = saleSource.SaleItems;
			
			if(saleItems.Contains(newSaleItem))
			{
				return;
			}

			SetPriceForNewSaleItem(saleSource, newSaleItem, priceData);
			(saleItems as IList).Add(newSaleItem);

			Recalculate(saleSource);
			TrySetMasterCallNomenclaturePrice(uow, saleSource);
		}
		
		public virtual Result TryRemoveSaleItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			ISaleItem item
			)
		{
			RemoveItem(uow, saleSource, item);
			return Result.Success();
		}
		
		protected virtual void RemoveItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			ISaleItem item)
		{
			RemoveSaleItem(uow, saleSource, item);
			AfterRemoveSaleItem(saleSource, item);
			TrySetMasterCallNomenclaturePrice(uow, saleSource);
		}

		protected virtual void AfterRemoveSaleItem(ISaleSource saleSource, ISaleItem item)
		{
			
		}
		
		protected virtual bool RemoveSaleItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			ISaleItem saleItem
			)
		{
			var saleItems = saleSource.SaleItems;
			
			if(!saleItems.Contains(saleItem))
			{
				return false;
			}

			var saleItemsList = saleItems as IList;

			if(saleItem.PromoSet != null)
			{
				var itemsToRemove = saleItems.Where(oi => oi.PromoSet == saleItem.PromoSet).ToList();
				foreach (var item in itemsToRemove)
				{
					saleItemsList.Remove(item);
				}
			}
			else
			{
				saleItemsList.Remove(saleItem);
			}

			return true;
		}
		
		public virtual void TryRemovePromoSets(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets
		)
		{
			var removed = false;
			
			foreach(var promoSet in promoSets)
			{
				removed |= RemovePromoSet(saleSource, promoSet);
			}
			
			if(removed)
			{
				UpdateDeliveryCost(uow, saleSource);
			}
		}
		
		public virtual bool TryRemovePromoSet(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			OnlineOrderTemplatePromoSet promoSet
		)
		{
			var removed = RemovePromoSet(saleSource, promoSet);

			if(removed)
			{
				UpdateDeliveryCost(uow, saleSource);
			}
			
			return removed;
		}
		
		public virtual void TryRemoveFreeRentPackages(
			ITemplateSaleSource saleSource,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages
		)
		{
			foreach(var freeRentPackage in freeRentPackages)
			{
				TryRemoveFreeRentPackage(saleSource, freeRentPackage);
			}
		}
		
		public virtual bool TryRemoveFreeRentPackage(
			ITemplateSaleSource saleSource,
			OnlineOrderTemplateFreeRentPackage freeRentPackage
		)
		{
			var rentPackages = saleSource.FreeRentPackages;
			
			if(!rentPackages.Contains(freeRentPackage))
			{
				return false;
			}

			var rentPackagesList = rentPackages as IList;
			rentPackagesList.Remove(freeRentPackage);

			return true;
		}

		public Result UpdateDeliveryCost(IUnitOfWork unitOfWork, ISaleSource saleSource)
		{
			var deliveryPriceResult = DeliveryPriceService.GetDeliveryPrice(unitOfWork, saleSource);

			if(deliveryPriceResult.IsFailure)
			{
				return Result.Failure(deliveryPriceResult.Errors);
			}
			
			UpdateDeliveryItem(
				unitOfWork,
				saleSource,
				NomenclatureRepository.GetPaidDelivery(unitOfWork),
				deliveryPriceResult.Value);
			
			return Result.Success();
		}
		
		public virtual void UpdateDeliveryItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			Nomenclature nomenclature,
			decimal price)
		{
			//TODO возможно стоит переделать пересчет стоимости платной доставки, т.к. она сейчас считается отдельно и ей ставится флаг IsUserPrice, что не совсем корректно
			//Т.к. запускается пересчет различных параметров, который может привести к добавлению платной доставки
			//создание строки с платной доставкой лучше запускать до ее поиска в коллекции
			var priceData = (SaleItemPriceType.User, price);
			var newDeliveryItem = SaleItemFactory.Create(saleSource, NewSaleItem.Create(nomenclature, 1, priceData));
			var currentDeliveryItem = saleSource.SaleItems
				.SingleOrDefault(x => x.Nomenclature.Id == NomenclatureSettings.PaidDeliveryNomenclatureId);

			if(price > 0)
			{
				AddOrUpdateDeliveryItem(uow, saleSource, currentDeliveryItem, newDeliveryItem, priceData);
				return;
			}
			
			if(currentDeliveryItem != null)
			{
				RemoveSaleItem(uow, saleSource, currentDeliveryItem);
			}
		}
		
		private void AddOrUpdateDeliveryItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			ISaleItem currentDeliveryItem,
			ISaleItem newDeliveryItem,
			(SaleItemPriceType PriceType, decimal Price) priceData)
		{
			if(currentDeliveryItem is null)
			{
				AddSaleItem(uow, saleSource, newDeliveryItem, priceData);
				return;
			}

			if(currentDeliveryItem.Price == priceData.Price)
			{
				return;
			}

			SetPrice(saleSource, currentDeliveryItem, priceData);
		}
		
		private bool RemovePromoSet(ITemplateSaleSource saleSource, OnlineOrderTemplatePromoSet promoSet)
		{
			var promoSets = saleSource.PromoSets;
			
			if(!promoSets.Contains(promoSet))
			{
				return false;
			}

			var promoSetsList = promoSets as IList;
			promoSetsList.Remove(promoSet);

			return true;
		}

		#endregion
	}

	public interface ITemplateSaleHandler
	{
		bool SetCount(ISaleSource saleSource, ISaleItem saleItem, decimal count);
		
		void SetPrice(
			ISaleSource saleSource,
			ISaleItem saleItem,
			(SaleItemPriceType PriceType, decimal Price) priceData
		);

		Result TryAddPromoSet(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			IInteractiveService interactiveService,
			PromotionalSet proSet
		);

		void TryAddFreeRentPackages(
			ITemplateSaleSource saleSource,
			IEnumerable<FreeRentPackage> rentPackages
		);
		
		void TryAddFreeRentPackage(
			ITemplateSaleSource saleSource,
			FreeRentPackage rentPackage
		);

		Result TryAddNomenclature(
			IUnitOfWork uow,
			ISaleSource saleSource,
			Nomenclature nomenclature,
			decimal count = 0,
			decimal discount = 0,
			IEnumerable<DiscountReasonBase> discountReasons = null
		);

		Result UpdateDeliveryCost(IUnitOfWork unitOfWork, ISaleSource saleSource);

		Result TryRemoveSaleItem(
			IUnitOfWork uow,
			ISaleSource saleSource,
			ISaleItem item
		);

		void TryRemovePromoSets(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets
		);

		bool TryRemovePromoSet(
			IUnitOfWork uow,
			ITemplateSaleSource saleSource,
			OnlineOrderTemplatePromoSet promoSet
		);

		void TryRemoveFreeRentPackages(
			ITemplateSaleSource saleSource,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages
		);

		bool TryRemoveFreeRentPackage(
			ITemplateSaleSource saleSource,
			OnlineOrderTemplateFreeRentPackage freeRentPackage
		);
	}
}
