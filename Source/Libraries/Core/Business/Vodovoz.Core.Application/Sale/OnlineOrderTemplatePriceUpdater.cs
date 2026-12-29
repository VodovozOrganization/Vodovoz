using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Service;
using Vodovoz.Settings.Nomenclature;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.EntityRepositories.Sale;
using VodovozBusiness.Nodes;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Sale
{
	/// <inheritdoc cref="IOnlineOrderTemplatePriceUpdater"/>
	public class OnlineOrderTemplatePriceUpdater : IOnlineOrderTemplatePriceUpdater
	{
		private readonly ILogger<OnlineOrderTemplatePriceUpdater> _logger;
		private readonly IOnlineOrderTemplateRepository _templateRepository;
		private readonly ITemplateSaleHandler _templateSaleHandler;
		private readonly IGoodsPriceCalculator _goodsPriceCalculator;
		private readonly ISaleDiscountController _discountController;
		private readonly IDiscountReasonSettings _discountReasonSettings;
		private readonly INomenclatureSettings _nomenclatureSettings;

		public OnlineOrderTemplatePriceUpdater(
			ILogger<OnlineOrderTemplatePriceUpdater> logger,
			IOnlineOrderTemplateRepository templateRepository,
			ITemplateSaleHandler templateSaleHandler,
			IGoodsPriceCalculator goodsPriceCalculator,
			ISaleDiscountController discountController,
			IDiscountReasonSettings discountReasonSettings,
			INomenclatureSettings nomenclatureSettings)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_templateRepository = templateRepository ?? throw new ArgumentNullException(nameof(templateRepository));
			_templateSaleHandler = templateSaleHandler ?? throw new ArgumentNullException(nameof(templateSaleHandler));
			_goodsPriceCalculator = goodsPriceCalculator ?? throw new ArgumentNullException(nameof(goodsPriceCalculator));
			_discountController = discountController ?? throw new ArgumentNullException(nameof(discountController));
			_discountReasonSettings = discountReasonSettings ?? throw new ArgumentNullException(nameof(discountReasonSettings));
			_nomenclatureSettings = nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings));
		}

		/// <inheritdoc/>
		public async Task<(decimal TemplateSum, IEnumerable<(decimal Sum, OnlineOrderTemplateSaleItem SaleItem)> SaleItemsWithSum)> UpdateTemplatePricesAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			OnlineOrdersTemplatesData templatesWithItems,
			CancellationToken cancellationToken)
		{
			// типизированный список: строка доставки добавляется/удаляется в sale source через IList
			var saleItems = templatesWithItems.SaleItemsLookup[template.Id].ToList();
			var author = uow.GetById<Employee>(template.AuthorId);
			var counterparty = uow.GetById<Counterparty>(template.CounterpartyId);
			var deliveryPoint = uow.GetById<DeliveryPoint>(template.DeliveryPointId);
			var promoSets = templatesWithItems.PromoSetsLookup[template.Id];
			var rentPackages = templatesWithItems.RentPackagesLookup[template.Id];
			
			var deliveryItemBefore = FindPaidDeliveryItem(saleItems);

			await UpdateTemplateDeliveryCostAsync(
				uow, template, author, counterparty, deliveryPoint, saleItems, promoSets, rentPackages);

			var saleItemsWithSum = await UpdateSaleItemPricesAsync(
				uow, saleItems, deliveryPoint, counterparty, cancellationToken);

			var templateSum = saleItemsWithSum.Sum(x => x.Sum);
			templateSum += await UpdatePromoSetPricesAsync(uow, promoSets, cancellationToken);
			templateSum += await UpdateRentPackagePricesAsync(uow, rentPackages, cancellationToken);
			
			await SaveDeliveryItemChangesAsync(uow, saleItems, deliveryItemBefore, cancellationToken);

			return (templateSum, saleItemsWithSum);
		}

		/// <inheritdoc/>
		public async Task UpdateTemplatePricesAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			CancellationToken cancellationToken)
		{
			var templateData = await _templateRepository.GetSavedOnlineOrderTemplateDataAsync(uow, template.Id);

			// типизированный список: строка доставки добавляется/удаляется в sale source через IList
			var saleItems = templateData.SaleItems.ToList();
			
			var deliveryItemBefore = FindPaidDeliveryItem(saleItems);

			await UpdateTemplateDeliveryCostAsync(
				uow,
				template,
				templateData.Author,
				templateData.Counterparty,
				templateData.DeliveryPoint,
				saleItems,
				templateData.PromoSets,
				templateData.FreeRentPackages
				);

			await UpdateSaleItemPricesAsync(uow, saleItems, templateData.DeliveryPoint, templateData.Counterparty, cancellationToken);
			await UpdatePromoSetPricesAsync(uow, templateData.PromoSets, cancellationToken);
			await UpdateRentPackagePricesAsync(uow, templateData.FreeRentPackages, cancellationToken);
			
			await SaveDeliveryItemChangesAsync(uow, saleItems, deliveryItemBefore, cancellationToken);
		}

		/// <summary>
		/// Пересчёт строки платной доставки шаблона через sale handler.
		/// Если пересчитать не удалось (например, район не найден) - доставку не трогаем,
		/// проблема всплывёт при валидации заказа
		/// </summary>
		private async Task UpdateTemplateDeliveryCostAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			Employee author,
			Counterparty counterparty,
			DeliveryPoint deliveryPoint,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> rentPackages)
		{
			var saleSource = OnlineOrderTemplateSaleSource.Create(
				template,
				template.GetNearestDeliveryDate,
				author,
				counterparty,
				deliveryPoint,
				saleItems,
				promoSets,
				rentPackages);

			var result = _templateSaleHandler.UpdateDeliveryCost(uow, saleSource);

			if(result.IsFailure)
			{
				_logger.LogWarning(
					"Не удалось обновить стоимость доставки шаблона {TemplateId}: {Errors}",
					template.Id,
					result.GetErrorsString());
			}

			await Task.CompletedTask;
		}

		private async Task<IEnumerable<(decimal Sum, OnlineOrderTemplateSaleItem SaleItem)>> UpdateSaleItemPricesAsync(
			IUnitOfWork uow,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			CancellationToken cancellationToken)
		{
			var saleItemsWithSum = new List<(decimal Sum, OnlineOrderTemplateSaleItem SaleItem)>();

			foreach(var saleItem in saleItems)
			{
				// строку платной доставки не трогаем - её обработал sale handler
				if(saleItem.Nomenclature.Id == _nomenclatureSettings.PaidDeliveryNomenclatureId)
				{
					continue;
				}

				// цена устанавливается до скидки
				saleItem.Price = _goodsPriceCalculator
					.CalculateItemPrice(saleItems, deliveryPoint, counterparty, saleItem, false)
					.Price;

				AddAutoOrderDiscountIfNeeded(uow, saleItem);

				var discount = _discountController
					.CalculateTotalDiscountDetails(saleItem)
					.TotalDiscount;

				saleItemsWithSum.Add((saleItem.CurrentRawPrice - discount, saleItem));

				await uow.SaveAsync(saleItem, cancellationToken: cancellationToken);
			}

			return saleItemsWithSum;
		}

		private async Task<decimal> UpdatePromoSetPricesAsync(
			IUnitOfWork uow,
			IEnumerable<OnlineOrderTemplatePromoSet> templatePromoSets,
			CancellationToken cancellationToken)
		{
			var sum = 0m;

			foreach(var templatePromoSet in templatePromoSets)
			{
				templatePromoSet.Price = templatePromoSet.PromoSet.Sum();

				AddAutoOrderDiscountIfNeeded(uow, templatePromoSet);

				var discount = _discountController
					.CalculateTotalDiscountDetails(templatePromoSet)
					.TotalDiscount;

				sum += templatePromoSet.CurrentRawPrice - discount;

				await uow.SaveAsync(templatePromoSet, cancellationToken: cancellationToken);
			}

			return sum;
		}

		private async Task<decimal> UpdateRentPackagePricesAsync(
			IUnitOfWork uow,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> templateFreeRentPackages,
			CancellationToken cancellationToken)
		{
			var sum = 0m;

			foreach(var templateFreeRentPackage in templateFreeRentPackages)
			{
				if(templateFreeRentPackage.FreeRentPackage is null)
				{
					continue;
				}

				templateFreeRentPackage.Price = templateFreeRentPackage.FreeRentPackage.Deposit;
				sum += templateFreeRentPackage.CurrentRawPrice;

				await uow.SaveAsync(templateFreeRentPackage, cancellationToken: cancellationToken);
			}

			return sum;
		}

		/// <summary>
		/// Добавление основания скидки за автозаказ, если он ещё не добавлен
		/// </summary>
		private void AddAutoOrderDiscountIfNeeded(IUnitOfWork uow, IApplyDiscountReasonItem saleItem)
		{
			var autoOrderDiscount = uow.GetById<AutoOrderDiscount>(_discountReasonSettings.AutoOrderDiscountReasonId);

			if(autoOrderDiscount is null)
			{
				throw new InvalidOperationException(
					"Не найдена скидка за автозаказ! Проверьте параметр DiscountReason.AutoOrderDiscountReasonId в базе или само основание");
			}

			if(saleItem.DiscountReasons.Any(x => x.Id == autoOrderDiscount.Id))
			{
				return;
			}

			var result = _discountController.AddDiscountFromDiscountReason(autoOrderDiscount, saleItem);

			if(result.IsFailure)
			{
				_logger.LogWarning(
					"Не удалось применить скидку за автозаказ: {Errors}",
					result.GetErrorsString());
			}
		}
		
		private ISaleItem FindPaidDeliveryItem(IEnumerable<ISaleItem> saleItems) =>
			saleItems.SingleOrDefault(
				x => x.Nomenclature is not null
					&& x.Nomenclature.Id == _nomenclatureSettings.PaidDeliveryNomenclatureId);
		
		private async Task SaveDeliveryItemChangesAsync(
			IUnitOfWork uow,
			IEnumerable<ISaleItem> saleItems,
			ISaleItem deliveryItemBefore,
			CancellationToken cancellationToken)
		{
			var deliveryItemAfter = FindPaidDeliveryItem(saleItems);
			
			// у шаблона нет каскада на позиции продажи: новая строка доставки сохраняется явно
			if(deliveryItemAfter is not null && deliveryItemAfter.Id == 0)
			{
				await uow.SaveAsync(deliveryItemAfter, cancellationToken: cancellationToken);
			}
			
			// доставка больше не нужна - строку удаляем явно
			if(deliveryItemBefore is not null && deliveryItemAfter is null)
			{
				await uow.DeleteAsync(deliveryItemBefore, cancellationToken: cancellationToken);
			}
		}
	}
}
