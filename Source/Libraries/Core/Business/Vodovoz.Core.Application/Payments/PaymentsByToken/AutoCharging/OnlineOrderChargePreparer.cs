using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Application.Sale;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Service;
using Vodovoz.EntityRepositories.Goods;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Service;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <inheritdoc cref="IOnlineOrderChargePreparer"/>
	public class OnlineOrderChargePreparer : IOnlineOrderChargePreparer
	{
		private readonly ILogger<OnlineOrderChargePreparer> _logger;
		private readonly IGoodsPriceCalculator _goodsPriceCalculator;
		private readonly IDeliveryPriceService _deliveryPriceService;
		private readonly INomenclatureSettings _nomenclatureSettings;
		private readonly INomenclatureRepository _nomenclatureRepository;
		private readonly ISaleDiscountController _discountController;

		public OnlineOrderChargePreparer(
			ILogger<OnlineOrderChargePreparer> logger,
			IGoodsPriceCalculator goodsPriceCalculator,
			IDeliveryPriceService deliveryPriceService,
			INomenclatureSettings nomenclatureSettings,
			INomenclatureRepository nomenclatureRepository,
			ISaleDiscountController discountController
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_goodsPriceCalculator = goodsPriceCalculator ?? throw new ArgumentNullException(nameof(goodsPriceCalculator));
			_deliveryPriceService = deliveryPriceService ?? throw new ArgumentNullException(nameof(deliveryPriceService));
			_nomenclatureSettings = nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings));
			_nomenclatureRepository = nomenclatureRepository ?? throw new ArgumentNullException(nameof(nomenclatureRepository));
			_discountController = discountController ?? throw new ArgumentNullException(nameof(discountController));
		}

		/// <inheritdoc/>
		public async Task PrepareForChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken
			)
		{
			UpdateSaleItemPrices(onlineOrder);
			UpdatePromoSetPrices(onlineOrder);
			UpdateRentPackagePrices(onlineOrder);

			var deliverySum = UpdateDeliveryItem(uow, onlineOrder);

			onlineOrder.OnlineOrderSum = CalculateCurrentSum(onlineOrder, deliverySum);

			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
		}

		private void UpdateSaleItemPrices(OnlineOrder onlineOrder)
		{
			foreach(var onlineOrderItem in onlineOrder.OnlineOrderItems)
			{
				if(IsSkippedFromPriceUpdate(onlineOrderItem))
				{
					continue;
				}

				// тот же калькулятор и тот же оверлоад, что использует валидатор заказа
				var price = _goodsPriceCalculator
					.CalculateItemPrice(
						onlineOrder.OnlineOrderItems,
						onlineOrder.DeliveryPoint,
						onlineOrder.Counterparty,
						onlineOrderItem,
						false)
					.Price;

				onlineOrderItem.Price = price;
			}
		}

		private bool IsSkippedFromPriceUpdate(OnlineOrderItem onlineOrderItem) =>
			onlineOrderItem.PromoSet is not null
			|| onlineOrderItem.Nomenclature is null
			|| onlineOrderItem.NomenclatureId == _nomenclatureSettings.PaidDeliveryNomenclatureId
			|| onlineOrderItem.NomenclatureId == _nomenclatureSettings.FastDeliveryNomenclatureId;

		private void UpdatePromoSetPrices(OnlineOrder onlineOrder)
		{
			// промонаборы онлайн заказа есть только в V2 (автозаказы всегда V2)
			if(onlineOrder is not OnlineOrderV2 onlineOrderV2)
			{
				return;
			}

			foreach(var onlinePromoSet in onlineOrderV2.PromoSets)
			{
				onlinePromoSet.Price = onlinePromoSet.PromoSet.Sum();
			}
		}

		private void UpdateRentPackagePrices(OnlineOrder onlineOrder)
		{
			foreach(var onlineRentPackage in onlineOrder.OnlineRentPackages)
			{
				if(onlineRentPackage.FreeRentPackage is not null)
				{
					onlineRentPackage.Price = onlineRentPackage.FreeRentPackage.Deposit;
				}
			}
		}

		private decimal UpdateDeliveryItem(
			IUnitOfWork uow,
			OnlineOrder onlineOrder
			)
		{
			if(onlineOrder.IsSelfDelivery || onlineOrder.DeliveryPoint?.District is null)
			{
				// самовывоз или район не определён - валидатор доставку не проверяет
				return 0m;
			}

			var deliveryPriceResult = _deliveryPriceService.GetDeliveryPrice(uow, onlineOrder);

			if(deliveryPriceResult.IsFailure)
			{
				// не удалось рассчитать стоимость доставки - строку не трогаем,
				// валидатор даст ошибку и заказ уйдёт на ручную обработку
				_logger.LogWarning(
					"Не удалось рассчитать стоимость доставки для онлайн заказа {OnlineOrderId}",
					onlineOrder.Id);

				return 0m;
			}

			var deliveryPrice = deliveryPriceResult.Value;

			var paidDeliveryItem = onlineOrder.OnlineOrderItems
				.SingleOrDefault(
					x => x.PromoSet is null
						&& x.NomenclatureId == _nomenclatureSettings.PaidDeliveryNomenclatureId);

			if(deliveryPrice > 0)
			{
				if(paidDeliveryItem is null)
				{
					var paidDeliveryNomenclature = _nomenclatureRepository.GetPaidDelivery(uow);

					var newDeliveryItem = OnlineOrderItem.Create(
						_nomenclatureSettings.PaidDeliveryNomenclatureId,
						1,
						false,
						deliveryPrice,
						deliveryPrice,
						null,
						paidDeliveryNomenclature,
						onlineOrder);

					onlineOrder.OnlineOrderItems.Add(newDeliveryItem);
				}
				else if(paidDeliveryItem.Price != deliveryPrice)
				{
					paidDeliveryItem.Price = deliveryPrice;
				}

				return deliveryPrice;
			}

			if(paidDeliveryItem is not null)
			{
				// доставка больше не нужна - убираем строку, каскад AllDeleteOrphan удалит её
				onlineOrder.OnlineOrderItems.Remove(paidDeliveryItem);
			}

			return 0m;
		}

		/// <summary>
		/// Текущая сумма заказа - зеркалит расчёт валидатора
		/// (ValidateTotalSum по CheckOnlineOrderSum), с тем же округлением по позициям
		/// </summary>
		private decimal CalculateCurrentSum(OnlineOrder onlineOrder, decimal deliverySum)
		{
			var sum = 0m;

			foreach(var onlineOrderItem in onlineOrder.OnlineOrderItems)
			{
				if(IsSkippedFromPriceUpdate(onlineOrderItem))
				{
					continue;
				}

				var discountMoney = _discountController
					.CalculateTotalDiscountDetails(onlineOrderItem)
					.TotalDiscount;

				sum += Math.Round(onlineOrderItem.Count * onlineOrderItem.Price - discountMoney, 2);
			}

			if(onlineOrder is OnlineOrderV2 onlineOrderV2)
			{
				foreach(var onlinePromoSet in onlineOrderV2.PromoSets)
				{
					var promoSetPrice = onlinePromoSet.PromoSet.Sum();

					var discount = onlinePromoSet.DiscountReasons.Sum(
						reason => _discountController.CalculateMoneyDiscount(
							promoSetPrice * onlinePromoSet.Count,
							reason,
							onlinePromoSet.PersonalDiscount));

					sum += Math.Round(onlinePromoSet.Count * promoSetPrice - discount, 2);
				}
			}

			foreach(var onlineRentPackage in onlineOrder.OnlineRentPackages)
			{
				sum += Math.Round(
					onlineRentPackage.Count * (onlineRentPackage.FreeRentPackage?.Deposit ?? 0m),
					2);
			}

			sum += Math.Round(deliverySum, 2);

			return sum;
		}
	}
}
