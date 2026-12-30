using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Service;
using Vodovoz.EntityRepositories;
using Vodovoz.EntityRepositories.Goods;
using Vodovoz.Extensions;
using Vodovoz.Settings.Nomenclature;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Factories;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class OrderFromOnlineOrderCreator : IOrderFromOnlineOrderCreator
	{
		private readonly ILogger<OrderFromOnlineOrderCreator> _logger;
		private readonly IOrderSettings _orderSettings;
		private readonly INomenclatureRepository _nomenclatureRepository;
		private readonly INomenclatureSettings _nomenclatureSettings;
		private readonly IPhoneRepository _phoneRepository;
		private readonly IOrderContractUpdater _contractUpdater;
		private readonly IOrderSaleHandler _saleHandler;
		private readonly IGoodsPriceCalculator _goodsPriceCalculator;
		private readonly INewOrderSaleItemsFromPromoSetCreator _saleItemsFromPromoSetCreator;

		public OrderFromOnlineOrderCreator(
			ILogger<OrderFromOnlineOrderCreator> logger,
			IOrderSettings orderSettings,
			INomenclatureRepository nomenclatureRepository,
			INomenclatureSettings nomenclatureSettings,
			IPhoneRepository phoneRepository,
			IOrderContractUpdater contractUpdater,
			IOrderSaleHandler saleHandler,
			IGoodsPriceCalculator goodsPriceCalculator,
			INewOrderSaleItemsFromPromoSetCreator saleItemsFromPromoSetCreator
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_orderSettings = orderSettings ?? throw new ArgumentNullException(nameof(orderSettings));
			_nomenclatureRepository = nomenclatureRepository ?? throw new ArgumentNullException(nameof(nomenclatureRepository));
			_nomenclatureSettings = nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings));
			_phoneRepository = phoneRepository ?? throw new ArgumentNullException(nameof(phoneRepository));
			_contractUpdater = contractUpdater ?? throw new ArgumentNullException(nameof(contractUpdater));
			_saleHandler = saleHandler ?? throw new ArgumentNullException(nameof(saleHandler));
			_goodsPriceCalculator = goodsPriceCalculator ?? throw new ArgumentNullException(nameof(goodsPriceCalculator));
			_saleItemsFromPromoSetCreator = saleItemsFromPromoSetCreator ?? throw new ArgumentNullException(nameof(saleItemsFromPromoSetCreator));
		}

		public Order CreateOrderFromOnlineOrder(IUnitOfWork uow, Employee orderCreator, OnlineOrder onlineOrder)
		{
			var order = new Order
			{
				UoW = uow
			};

			return FillOrderFromOnlineOrder(uow, order, onlineOrder, author: orderCreator);
		}

		public Order FillOrderFromOnlineOrder(
			IUnitOfWork uow,
			Order order,
			OnlineOrder onlineOrder,
			Employee author = null,
			bool manualCreation = false)
		{
			_saleHandler.SetSource(order);
			var paymentFrom = onlineOrder.OnlinePaymentSource.HasValue
				? uow.GetById<PaymentFrom>(
					onlineOrder.OnlinePaymentSource.ConvertToPaymentFromId(_orderSettings))
				: null;

			if(author != null)
			{
				order.Author = author;
			}
			
			order.UpdateClient(onlineOrder.Counterparty, _contractUpdater, out var updateClientMessage);
			order.UpdateDeliveryPoint(onlineOrder.DeliveryPoint, _contractUpdater);
			order.SelfDelivery = onlineOrder.IsSelfDelivery;
			order.UpdateDeliveryDate(onlineOrder.DeliveryDate, _contractUpdater, out var updateDeliveryDateMessage);
			order.DeliverySchedule = onlineOrder.DeliverySchedule;
			order.IsFastDelivery = onlineOrder.IsFastDelivery;
			order.UpdatePaymentType(onlineOrder.OnlineOrderPaymentType.ToOrderPaymentType(), _contractUpdater);
			order.BottlesReturn = onlineOrder.BottlesReturn;
			order.OnlinePaymentNumber = onlineOrder.OnlinePayment;
			order.UpdatePaymentByCardFrom(paymentFrom, _contractUpdater);
			order.Trifle = onlineOrder.Trifle;
			order.DontArriveBeforeInterval = onlineOrder.DontArriveBeforeInterval;

			if(!string.IsNullOrWhiteSpace(onlineOrder.OnlineOrderComment))
			{
				order.Comment = onlineOrder.OnlineOrderComment;
				order.HasCommentForDriver = true;
			}
			
			FillContactPhone(order.UoW, order, onlineOrder.Source, onlineOrder.ContactPhone);
			
			if(!order.SelfDelivery)
			{
				order.CallBeforeArrivalMinutes = onlineOrder.CallBeforeArrivalMinutes;
				order.IsDoNotMakeCallBeforeArrival = !onlineOrder.CallBeforeArrivalMinutes.HasValue;
			}
			else
			{
				order.SelfDeliveryGeoGroup = onlineOrder.SelfDeliveryGeoGroup;
			}
			
			_contractUpdater.UpdateOrCreateContract(uow, order);

			if(order.Client is null)
			{
				return order;
			}
			
			if(order.Client.ReasonForLeaving == ReasonForLeaving.Unknown)
			{
				order.Client.ReasonForLeaving = ReasonForLeaving.ForOwnNeeds;
			}

			FillOrderGoods(uow, order, onlineOrder, manualCreation);

			return order;
		}

		private void FillContactPhone(IUnitOfWork uow, Order order, Source source, string onlineOrderContactPhone)
		{
			if(string.IsNullOrWhiteSpace(onlineOrderContactPhone))
			{
				return;
			}

			var digitsNumber = onlineOrderContactPhone.TrimStart('+', '7');

			if(!digitsNumber.StartsWith("9"))
			{
				_logger.LogWarning(
					"Контактный телефон неизвестного формата. Пришел {ContactPhone}, а должен был быть мобильный номер",
					onlineOrderContactPhone);
				return;
			}

			var phones = _phoneRepository.GetPhonesByNumber(uow, digitsNumber);
			var clientPhone = phones.FirstOrDefault(
				x => x.Counterparty?.Id == order.Client?.Id
				|| x.DeliveryPoint?.Id == order.DeliveryPoint?.Id);

			if(clientPhone is null)
			{
				//с сайта не пишется контактный номер в комменте,
				//поэтому переносим его вручную, если такого нет в базе
				if(source == Source.VodovozWebSite)
				{
					var sb = new StringBuilder();
					const string contactPhoneMessage = "Номер телефона для связи: ";
					
					if(!string.IsNullOrWhiteSpace(order.Comment))
					{
						sb.AppendLine(order.Comment);
					}

					sb.Append(contactPhoneMessage);
					sb.Append(onlineOrderContactPhone);
					
					order.Comment = sb.ToString();
					return;
				}
				_logger.LogWarning("Не нашли в базе контактный номер {ContactPhone}, не записываем его в заказ", onlineOrderContactPhone);
				return;
			}

			order.ContactPhone = clientPhone;
		}

		private void FillOrderGoods(IUnitOfWork uow, Order order, OnlineOrder onlineOrder, bool manualCreation)
		{
			var onlineOrderV2 = onlineOrder.As<OnlineOrderV2>();
			var applyBonuses = onlineOrder.AreBonusesWrittenOffConfirmed;

			if(onlineOrderV2 is null)
			{
				FillOrderGoodsFromOnlineOrder(
					uow,
					order,
					onlineOrder.OnlineOrderItems,
					onlineOrder.OnlineRentPackages,
					manualCreation,
					applyBonuses);
			}
			else
			{
				FillOrderGoodsFromOnlineOrderV2(
					uow,
					order,
					onlineOrderV2.OnlineOrderItems,
					onlineOrderV2.PromoSets,
					onlineOrderV2.OnlineRentPackages,
					manualCreation,
					applyBonuses);
			}
		}

		private void FillOrderGoodsFromPartOrder(
			IUnitOfWork uow,
			Order order,
			PartOrderWithGoods partOrder)
		{
			AddOrderItems(uow, order, partOrder.Goods);
			AddOrderEquipments(uow, order, partOrder.OrderEquipments);
		}

		private void FillOrderGoodsFromOnlineOrder(
			IUnitOfWork uow,
			Order order,
			IEnumerable<IProduct> onlineOrderItems,
			IEnumerable<OnlineFreeRentPackage> onlineRentPackages,
			bool manualCreation,
			bool applyBonuses)
		{
			AddOrderItems(uow, order, onlineOrderItems, manualCreation, applyBonuses);
			AddFreeRentPackages(uow, order, onlineRentPackages);
		}

		private void FillOrderGoodsFromOnlineOrderV2(
			IUnitOfWork uow,
			Order order,
			IEnumerable<OnlineOrderItem> onlineOrderItems,
			IEnumerable<OnlineOrderPromoSet> promoSets,
			IEnumerable<OnlineFreeRentPackage> onlineRentPackages,
			bool manualCreation,
			bool applyBonuses)
		{
			AddNomenclatures(uow, order, onlineOrderItems, promoSets, manualCreation, applyBonuses);
			AddFreeRentPackages(uow, order, onlineRentPackages);
		}

		private void AddOrderItems(
			IUnitOfWork uow,
			Order order,
			IEnumerable<IProduct> onlineOrderItems,
			bool manualCreation = false,
			bool applyBonuses = true)
		{
			AddNomenclatures(uow, order, onlineOrderItems, manualCreation, applyBonuses);
		}

		private void AddNomenclatures(
			IUnitOfWork uow,
			Order order,
			IEnumerable<IProduct> onlineOrderItems,
			bool manualCreation = false,
			bool applyBonuses = true)
		{
			var onlineOrderPromoSets = onlineOrderItems
				.Where(x => x.PromoSet != null)
				.ToLookup(x => x.PromoSet.Id);

			var otherItems =
				onlineOrderItems
					.Where(x => x.PromoSet is null);

			TryAddPromoSets(uow, order, onlineOrderPromoSets, applyBonuses);

			if(manualCreation)
			{
				TryAddOtherItemsFromManualCreationOrder(uow, order, otherItems, applyBonuses);
			}
			else
			{
				TryAddOtherItemsFromAutoCreationOrder(uow, order, otherItems, applyBonuses);
			}
		}
		
		private void AddNomenclatures(
			IUnitOfWork uow,
			Order order,
			IEnumerable<IProduct> onlineOrderItems,
			IEnumerable<OnlineOrderPromoSet> promoSets,
			bool manualCreation = false,
			bool applyBonuses = true)
		{
			TryAddPromoSets(uow, order, promoSets, applyBonuses);

			if(manualCreation)
			{
				TryAddOtherItemsFromManualCreationOrder(uow, order, onlineOrderItems, applyBonuses);
			}
			else
			{
				TryAddOtherItemsFromAutoCreationOrder(uow, order, onlineOrderItems, applyBonuses);
			}
		}

		private void TryAddPromoSets(
			IUnitOfWork uow,
			Order order,
			ILookup<int, IProduct> onlineOrderPromoSets,
			bool applyBonuses = true)
		{
			var addedPromoSetsForNewClients = new Dictionary<int, bool>();
			
			foreach(var onlineOrderItemGroup in onlineOrderPromoSets)
			{
				var promoSet = onlineOrderItemGroup.First().PromoSet;
				var existingOrderItems = order.OrderItems.ToList();
				
				if(promoSet.PromotionalSetForNewClients && addedPromoSetsForNewClients.Any())
				{
					continue;
				}

				var promoSetItemsCount = promoSet.PromotionalSetItems.Count;
				var onlinePromoItemsCount = onlineOrderItemGroup.Count();
				var promoSetCount = onlinePromoItemsCount / promoSetItemsCount;

				if(promoSetCount == default)
				{
					promoSetCount = 1;
				}

				for(var i = 0; i < promoSetCount; i++)
				{
					foreach(var proSetItem in promoSet.PromotionalSetItems)
					{
						order.AddNomenclature(
							uow,
							_contractUpdater,
							_saleHandler,
							_goodsPriceCalculator,
							NewOrderSaleItem.Create(
								proSetItem.Nomenclature,
								proSetItem.Count,
								priceData: default,
								proSetItem.IsDiscountInMoney ? proSetItem.DiscountMoney : proSetItem.Discount,
								proSetItem.IsDiscountInMoney,
								null,
								proSetItem.PromoSet
								));
					}
					
					order.ObservablePromotionalSets.Add(promoSet);
					
					if(promoSet.PromotionalSetForNewClients)
					{
						addedPromoSetsForNewClients.Add(promoSet.Id, true);
						break;
					}
				}

				foreach(var onlineOrderItem in onlineOrderItemGroup)
				{
					ApplyBonusesWrittenOff(order, onlineOrderItem, existingOrderItems, applyBonuses);
				}
			}
		}
		
		private void TryAddPromoSets(
			IUnitOfWork uow,
			Order order,
			IEnumerable<OnlineOrderPromoSet> onlineOrderPromoSets,
			bool applyBonuses = true)
		{
			var addedPromoSetsForNewClients = new Dictionary<int, bool>();
			
			foreach(var onlineOrderPromoSet in onlineOrderPromoSets)
			{
				var promoSet = onlineOrderPromoSet.PromoSet;
				var existingOrderItems = order.OrderItems.ToList();
				
				if(promoSet.PromotionalSetForNewClients && addedPromoSetsForNewClients.Any())
				{
					continue;
				}

				var newOrderItemsList =
					_saleItemsFromPromoSetCreator.Create(uow, onlineOrderPromoSet, order.HasPermissionsForAlternativePrice);

				foreach(var newOrderItems in newOrderItemsList)
				{
					foreach(var newOrderItem in newOrderItems)
					{
						order.AddNomenclature(
							uow,
							_contractUpdater,
							_saleHandler,
							_goodsPriceCalculator,
							newOrderItem
						);
					}

					order.ObservablePromotionalSets.Add(promoSet);

					if(promoSet.PromotionalSetForNewClients)
					{
						addedPromoSetsForNewClients.Add(promoSet.Id, true);
						break;
					}
				}

				ApplyPromoSetBonuses(
					order,
					existingOrderItems,
					onlineOrderPromoSet.BonusesWrittenOff,
					onlineOrderPromoSet.Id.ToString(),
					applyBonuses);
			}
		}

		private static void ApplyPromoSetBonuses(
			Order order,
			IReadOnlyCollection<OrderItem> existingOrderItems,
			int bonusesWrittenOff,
			string mindboxLineId,
			bool applyBonuses = true)
		{
			var addedOrderItems = order.OrderItems
				.Where(orderItem => !existingOrderItems.Contains(orderItem))
				.ToList();

			if(addedOrderItems.Count == 0)
			{
				return;
			}

			if(!string.IsNullOrWhiteSpace(mindboxLineId))
			{
				foreach(var orderItem in addedOrderItems)
				{
					orderItem.MindboxLineId = mindboxLineId;
				}
			}

			if(!applyBonuses || bonusesWrittenOff <= 0)
			{
				return;
			}

			var weights = addedOrderItems.ToDictionary(orderItem => orderItem, orderItem => orderItem.ActualSum);
			var totalWeight = weights.Values.Sum();
			var remaining = bonusesWrittenOff;

			for(var i = 0; i < addedOrderItems.Count; i++)
			{
				var orderItem = addedOrderItems[i];
				var bonus = i == addedOrderItems.Count - 1
					? remaining
					: totalWeight > 0
						? (int)Math.Round(bonusesWrittenOff * weights[orderItem] / totalWeight, MidpointRounding.AwayFromZero)
						: 0;

				bonus = Math.Min(bonus, remaining);
				orderItem.BonusesWrittenOff = bonus;
				remaining -= bonus;
			}
		}
		
		private void TryAddOtherItemsFromManualCreationOrder(
			IUnitOfWork uow,
			Order order,
			IEnumerable<IProduct> otherItems,
			bool applyBonuses = true)
		{
			foreach(var product in otherItems)
			{
				if(product.Nomenclature is null)
				{
					continue;
				}
				
				if(_nomenclatureSettings.PaidDeliveryNomenclatureId == product.Nomenclature.Id
					|| _nomenclatureSettings.FastDeliveryNomenclatureId == product.Nomenclature.Id)
				{
					continue;
				}

				var existingOrderItems = order.OrderItems.ToList();

				if(product is OnlineOrderItem onlineOrderItem
					&& onlineOrderItem.OnlineOrderErrorState.HasValue
					&& onlineOrderItem.OnlineOrderErrorState == OnlineOrderErrorState.WrongDiscountParametersOrIsNotApplicable)
				{
					order.AddNomenclature(
						uow,
						_contractUpdater,
						_saleHandler,
						_goodsPriceCalculator,
						NewOrderSaleItem.Create(
							product.Nomenclature,
							product.Count,
							giftItem: product.GiftItem)
						);
				}
				else
				{
					order.AddNomenclature(
						uow,
						_contractUpdater,
						_saleHandler,
						_goodsPriceCalculator,
						NewOrderSaleItem.Create(
							product.Nomenclature,
							product.Count,
							priceData: default,
							product.GetDiscount,
							product.IsDiscountInMoney,
							discountReasons: product.DiscountReasons,
							giftItem: product.GiftItem
							)
						);
				}

				ApplyBonusesWrittenOff(order, product, existingOrderItems, applyBonuses);
			}
		}
		
		private void TryAddOtherItemsFromAutoCreationOrder(
			IUnitOfWork uow,
			Order order,
			IEnumerable<IProduct> onlineOrderItems,
			bool applyBonuses = true)
		{
			foreach(var onlineOrderItem in onlineOrderItems)
			{
				if(onlineOrderItem.Nomenclature is null)
				{
					continue;
				}

				var existingOrderItems = order.OrderItems.ToList();

				order.AddNomenclature(
					uow,
					_contractUpdater,
					_saleHandler,
					_goodsPriceCalculator,
					NewOrderSaleItem.Create(
						onlineOrderItem.Nomenclature,
						onlineOrderItem.Count,
						priceData: default,
						onlineOrderItem.GetDiscount,
						onlineOrderItem.IsDiscountInMoney,
						onlineOrderItem.DiscountReasons,
						giftItem: onlineOrderItem.GiftItem
						)
					);

				ApplyBonusesWrittenOff(order, onlineOrderItem, existingOrderItems, applyBonuses);
			}
		}

		private void ApplyBonusesWrittenOff(
			Order order,
			IProduct onlineOrderItem,
			IReadOnlyCollection<OrderItem> existingOrderItems,
			bool applyBonuses = true)
		{
			if(onlineOrderItem is OnlineOrderItem item)
			{
				var addedOrderItems = order.OrderItems
					.Where(orderItem => !existingOrderItems.Contains(orderItem))
					.ToList();

				var orderItem = addedOrderItems
					.FirstOrDefault(orderItem => orderItem.Nomenclature?.Id == item.NomenclatureId)
					?? addedOrderItems.LastOrDefault()
					?? order.OrderItems.FirstOrDefault(orderItem =>
						orderItem.Nomenclature?.Id == item.NomenclatureId
						&& !orderItem.MindboxAllocations.Any(allocation => allocation.OnlineOrderItem?.Id == item.Id));

				if(orderItem is null)
				{
					return;
				}

				orderItem.BonusesWrittenOff = applyBonuses ? item.BonusesWrittenOff : 0;
				orderItem.MindboxLineId = item.Id.ToString();

				orderItem.MindboxAllocations.Add(new OnlineOrderItemOrderItem
				{
					OnlineOrderItem = item,
					OrderItem = orderItem,
					MindboxLineId = item.Id.ToString(),
					Quantity = item.Count,
					BonusesWrittenOff = item.BonusesWrittenOff
				});
			}
		}

		private void AddFreeRentPackages(IUnitOfWork uow, Order order, IEnumerable<OnlineFreeRentPackage> onlineRentPackages)
		{
			foreach(var onlineRentPackage in onlineRentPackages)
			{
				if(onlineRentPackage.FreeRentPackage is null)
				{
					continue;
				}
				
				var rentPackage = onlineRentPackage.FreeRentPackage;
				
				var existingItems = order.OrderEquipments
					.Where(x => x.OrderRentDepositItem != null || x.OrderRentServiceItem != null)
					.Select(x => x.Nomenclature.Id)
					.Distinct()
					.ToArray();

				var anyNomenclature = _nomenclatureRepository.GetAvailableNonSerialEquipmentForRent(
					order.UoW,
					rentPackage.EquipmentKind,
					existingItems);
				
				order.AddFreeRent(uow, _contractUpdater, _saleHandler, rentPackage, anyNomenclature);
			}
		}
		
		private void AddOrderEquipments(IUnitOfWork uow, Order order, IEnumerable<OrderEquipment> partOrderEquipments)
		{
			if(!partOrderEquipments.Any())
			{
				return;
			}

			foreach(var equipment in partOrderEquipments)
			{
				order.AddEquipmentFromPartOrder(equipment);
			}
			
			_saleHandler.UpdateRentsCount();
			order.UpdateDocuments();
		}
	}
}
