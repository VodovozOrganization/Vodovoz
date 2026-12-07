using System;
using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.EntityRepositories.RentPackages;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Extensions;

namespace Vodovoz.Core.Application.Sale
{
	/// <summary>
	/// Обработчик расхождений в бесплатных пакетах аренды шаблона.
	/// Во всех методах анализа расхождений возвращается true, если есть расхождение
	/// Иначе false
	/// </summary>
	public class OnlineOrderTemplateFreeRentPackagesDiscrepancyHandler :
		OnlineOrderTemplateItemDiscrepancyHandlerBase,
		IOnlineOrderTemplateFreeRentPackagesDiscrepancyHandler
	{
		private readonly IDiscountController _discountController;
		private readonly IRentPackageRepository _rentPackageRepository;

		public OnlineOrderTemplateFreeRentPackagesDiscrepancyHandler(
			IDiscountController discountController,
			IRentPackageRepository rentPackageRepository
			)
		{
			_discountController = discountController ?? throw new ArgumentNullException(nameof(discountController));
			_rentPackageRepository = rentPackageRepository ?? throw new ArgumentNullException(nameof(rentPackageRepository));
		}
		
		/// <inheritdoc/>
		public void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages
			)
		{
			foreach(var templateFreeRentPackage in freeRentPackages)
			{
				AnalyzeItem(uow, source, templateFreeRentPackage);
			}
		}

		/// <inheritdoc/>
		public void Analyze(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplateFreeRentPackage templateFreeRentPackage
		)
		{
			AnalyzeItem(uow, source, templateFreeRentPackage);
		}

		private void AnalyzeItem(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplateFreeRentPackage templateFreeRentPackage
		)
		{
			var priceChanged = false;
			var discountChanged = false;
			var	discountReasonArchived = false;
			var positionUnavailable = false;
			
			priceChanged = AnalyzePrice(templateFreeRentPackage);
			(discountChanged, discountReasonArchived) = AnalyzeDiscounts(templateFreeRentPackage);
			positionUnavailable = AnalyzeFreeRentPackage(uow, source, templateFreeRentPackage.FreeRentPackage);

			templateFreeRentPackage.Status = GetItemStatus(priceChanged, discountChanged, discountReasonArchived, positionUnavailable);
		}

		private bool AnalyzePrice(OnlineOrderTemplateFreeRentPackage templateFreeRentPackage)
		{
			var currentPrice = templateFreeRentPackage.FreeRentPackage.Deposit;

			templateFreeRentPackage.CalculatedPrice = currentPrice;
			return templateFreeRentPackage.CalculatedPrice != templateFreeRentPackage.Price;
		}

		private (bool discountChanged, bool discountReasonArchived) AnalyzeDiscounts(
			OnlineOrderTemplateFreeRentPackage templateFreeRentPackage
			)
		{
			var totalMoneyDiscount = 0m;
			
			foreach(var discountReason in templateFreeRentPackage.DiscountReasons)
			{
				if(discountReason.IsArchive)
				{
					return (false, true);
				}
				
				totalMoneyDiscount += _discountController.CalculateMoneyDiscount(
					templateFreeRentPackage.CurrentRawPrice, discountReason, templateFreeRentPackage.PersonalDiscount);
			}

			//TODO-5698 проверить раскладку скидок, чтобы скидки самого промика сюда не попадали
			if(totalMoneyDiscount != templateFreeRentPackage.MoneyDiscount)
			{
				return (true, false);
			}

			return (false, false);
		}

		private bool AnalyzeFreeRentPackage(
			IUnitOfWork uow,
			Source source,
			FreeRentPackage freeRentPackage)
		{
			if(freeRentPackage.IsArchive)
			{
				return true;
			}

			return !_rentPackageRepository.AvailableForSaleFreeRentPackageBySource(uow, freeRentPackage.Id, source.ToGoodsOnlineParameterType());
		}
	}

	public interface IOnlineOrderTemplateFreeRentPackagesDiscrepancyHandler
	{
		/// <summary>
		/// Анализ расхождений в позициц на продажу шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="freeRentPackages">Бесплатные пакеты аренды</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages
		);
		
		/// <summary>
		/// Анализ расхождений в позициц на продажу шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="freeRentPackage">Бесплатный пакет аренды</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplateFreeRentPackage freeRentPackage
		);
	}
}
