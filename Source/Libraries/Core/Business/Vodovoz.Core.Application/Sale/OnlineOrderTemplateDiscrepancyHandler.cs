using System;
using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Client;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrderTemplateDiscrepancyHandler : IOnlineOrderTemplateDiscrepancyHandler
	{
		private readonly IOnlineOrderTemplateSaleItemsDiscrepancyHandler _saleItemsDiscrepancyHandler;
		private readonly IOnlineOrderTemplatePromoSetsDiscrepancyHandler _promoSetsDiscrepancyHandler;
		private readonly IOnlineOrderTemplateFreeRentPackagesDiscrepancyHandler _freeRentPackagesDiscrepancyHandler;

		public OnlineOrderTemplateDiscrepancyHandler(
			IOnlineOrderTemplateSaleItemsDiscrepancyHandler saleItemsDiscrepancyHandler,
			IOnlineOrderTemplatePromoSetsDiscrepancyHandler promoSetsDiscrepancyHandler,
			IOnlineOrderTemplateFreeRentPackagesDiscrepancyHandler freeRentPackagesDiscrepancyHandler
			)
		{
			_saleItemsDiscrepancyHandler = saleItemsDiscrepancyHandler ?? throw new ArgumentNullException(nameof(saleItemsDiscrepancyHandler));
			_promoSetsDiscrepancyHandler = promoSetsDiscrepancyHandler ?? throw new ArgumentNullException(nameof(promoSetsDiscrepancyHandler));
			_freeRentPackagesDiscrepancyHandler =
				freeRentPackagesDiscrepancyHandler ?? throw new ArgumentNullException(nameof(freeRentPackagesDiscrepancyHandler));
		}

		public void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> rentPackages,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
			)
		{
			AnalyzeSaleItems(uow, source, saleItems, deliveryPoint, counterparty, hasPermissionsForAlternativePrice);
			AnalyzePromoSets(uow, source, promoSets);
			AnalyzeRentPackages(uow, source, rentPackages);
		}

		public void AnalyzeSaleItem(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> allSaleItems,
			OnlineOrderTemplateSaleItem saleItem,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice
			)
		{
			_saleItemsDiscrepancyHandler.Analyze(
				uow,
				source,
				allSaleItems,
				saleItem,
				deliveryPoint,
				counterparty,
				hasPermissionsForAlternativePrice
				);
		}
		
		public void AnalyzePromoSet(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplatePromoSet promoSet
		)
		{
			_promoSetsDiscrepancyHandler.Analyze(uow, source, promoSet);
		}
		
		public void AnalyzeFreeRentPackage(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplateFreeRentPackage rentPackage
		)
		{
			_freeRentPackagesDiscrepancyHandler.Analyze(uow, source, rentPackage);
		}

		private void AnalyzeSaleItems(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
			)
		{
			_saleItemsDiscrepancyHandler.Analyze(uow, source, saleItems, deliveryPoint, counterparty, hasPermissionsForAlternativePrice);
		}

		private void AnalyzePromoSets(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets
			)
		{
			_promoSetsDiscrepancyHandler.Analyze(uow, source, promoSets);
		}

		private void AnalyzeRentPackages(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> rentPackages
			)
		{
			_freeRentPackagesDiscrepancyHandler.Analyze(uow, source, rentPackages);
		}
	}
}
