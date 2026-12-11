using System;
using System.Collections.Generic;
using System.Linq;
using QS.DomainModel.UoW;
using Vodovoz;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Organizations;
using Vodovoz.Extensions;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Models.Orders
{
	public class OrderOrganizationChoice
	{
		public int OrderId { get; private set; }
		/// <summary>
		/// Идентификатор контрагента заказа
		/// </summary>
		public int? ClientId { get; private set; }
		public DateTime? DeliveryDate { get; private set; }
		public Subdivision AuthorSubdivision { get; private set; }
		public CounterpartyContract Contract { get; private set; }
		public DeliveryPoint DeliveryPoint { get; private set; }
		public Organization OurOrganization { get; private set; }
		public Organization ClientWorksThroughOrganization { get; private set; }
		public Organization CurrentOrderOrganization { get; private set; }
		public IEnumerable<IProduct> Goods { get; private set; }
		public IEnumerable<OrderEquipment> OrderEquipments { get; private set; }
		public IEnumerable<OrderDepositItem> OrderDepositItems { get; private set; }
		public bool IsSelfDelivery { get; private set; }
		public PaymentType PaymentType { get; private set; }
		public PaymentFrom PaymentFrom { get; private set; }
		public int? OnlinePaymentNumber { get; private set; }
		public bool IsSplitedOrder { get; private set; }

		/// <summary>
		/// Заказ уже оплачен онлайн
		/// </summary>
		public bool IsOrderPaid { get; private set; }

		/// <summary>
		/// Предполагает ли форма оплаты заказа отправку чека
		/// </summary>
		public bool IsSendingReceiptExpected { get; private set; }

		public static OrderOrganizationChoice Create(IUnitOfWork uow, IOrderSettings orderSettings, OnlineOrder onlineOrder)
		{
			var paymentFrom = onlineOrder.OnlinePaymentSource.HasValue
				? uow.GetById<PaymentFrom>(
					onlineOrder.OnlinePaymentSource.ConvertToPaymentFromId(orderSettings))
				: null;

			var onlineProducts = new List<IProduct>();
			var onlineOrderV2 = onlineOrder.As<OnlineOrderV2>();

			onlineProducts.AddRange(onlineOrder.OnlineOrderItems);
			
			if(onlineOrderV2 != null)
			{
				foreach(var onlineOrderPromoSet in onlineOrderV2.PromoSets)
				{
					var promoSet = onlineOrderPromoSet.PromoSet;
					
					if(promoSet is null)
					{
						continue;
					}

					onlineProducts
						.AddRange(promoSet.PromotionalSetItems
							.Select(promoSetItem => OnlineOrderItem.Create(
								promoSetItem.Nomenclature.Id,
								promoSetItem.Count * onlineOrderPromoSet.Count,
								promoSetItem.IsDiscountInMoney,
								false,
								promoSetItem.IsDiscountInMoney ? promoSetItem.DiscountMoney : promoSetItem.Discount,
								promoSetItem.Price().Price,
								promoSet.Id,
								new List<DiscountReasonBase>(),
								promoSetItem.Nomenclature,
								promoSet,
								onlineOrder)
							)
						);
				}
			}

			return new OrderOrganizationChoice
			{
				OrderId = 0,
				ClientId = onlineOrder.Counterparty?.Id,
				DeliveryDate = onlineOrder.DeliveryDate,
				AuthorSubdivision = onlineOrder.EmployeeWorkWith?.Subdivision,
				Contract = null,
				DeliveryPoint = onlineOrder.DeliveryPoint,
				OurOrganization = null,
				ClientWorksThroughOrganization = onlineOrder.Counterparty?.WorksThroughOrganization,
				CurrentOrderOrganization = null,
				Goods = onlineProducts,
				OrderEquipments = new List<OrderEquipment>(),
				OrderDepositItems = new List<OrderDepositItem>(),
				IsSelfDelivery = onlineOrder.IsSelfDelivery,
				PaymentType = onlineOrder.OnlineOrderPaymentType.ToOrderPaymentType(),
				PaymentFrom = paymentFrom,
				OnlinePaymentNumber = onlineOrder.OnlinePayment,
				IsSplitedOrder = false,
				IsOrderPaid = onlineOrder.OnlineOrderPaymentStatus == OnlineOrderPaymentStatus.Paid
			};
		}

		public static OrderOrganizationChoice Create(Order order)
		{
			return new OrderOrganizationChoice
			{
				OrderId = order.Id,
				ClientId = order.Client?.Id,
				DeliveryDate = order.DeliveryDate,
				AuthorSubdivision = order.Author?.Subdivision,
				Contract = order.Contract,
				DeliveryPoint = order.DeliveryPoint,
				OurOrganization = order.OurOrganization,
				ClientWorksThroughOrganization = order.Client?.WorksThroughOrganization,
				CurrentOrderOrganization = order.Contract?.Organization,
				Goods = order.OrderItems,
				OrderEquipments = order.OrderEquipments,
				OrderDepositItems = order.OrderDepositItems,
				IsSelfDelivery = order.SelfDelivery,
				PaymentType = order.PaymentType,
				PaymentFrom = order.PaymentByCardFrom,
				OnlinePaymentNumber = order.OnlinePaymentNumber,
				IsSplitedOrder = !string.IsNullOrWhiteSpace(order.OrderPartsIds),
				IsOrderPaid = order.PaymentType == PaymentType.PaidOnline && order.OnlinePaymentNumber.HasValue,
				IsSendingReceiptExpected = order.IsSendingReceiptExpectedByPaymentType
			};
		}
	}
}
