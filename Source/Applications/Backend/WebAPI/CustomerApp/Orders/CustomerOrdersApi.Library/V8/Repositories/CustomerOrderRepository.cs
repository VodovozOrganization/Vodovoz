using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CustomerOrdersApi.Library.V8.Dto.Orders;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Orders;

namespace CustomerOrdersApi.Library.V8.Repositories
{
	public class CustomerOrderRepository : ICustomerOrderRepository
	{
		/// <inheritdoc/>
		public IEnumerable<OrderDto> GetCounterpartyOrdersFromOnlineOrders(
			IUnitOfWork uow,
			int counterpartyId,
			DateTime ratingAvailableFrom,
			IEnumerable<ExternalOrderStatus> orderStatuses = null)
		{
			var statusesList = orderStatuses?.ToArray();
			var timer = uow.Session.Query<OnlineOrderTimers>().FirstOrDefault();
			var orders = uow.Session.Query<Order>()
				.Where(order => order.Client.Id == counterpartyId && order.OnlineOrder != null)
				.ToList();
			var result = new List<OrderDto>(orders.Count);

			foreach(var order in orders)
			{
				var onlineOrder = order.OnlineOrder;

				if(onlineOrder is null)
				{
					continue;
				}

				var dto = MapOrderWithOnlineOrder(uow, order, onlineOrder, timer, ratingAvailableFrom);

				if(statusesList != null && statusesList.Length > 0 && !statusesList.Contains(dto.OrderStatus))
				{
					continue;
				}

				result.Add(dto);
			}

			return result;
		}

		public IEnumerable<OrderDto> GetCounterpartyOrdersWithoutOnlineOrders(
			IUnitOfWork uow,
			int counterpartyId,
			DateTime ratingAvailableFrom,
			IEnumerable<ExternalOrderStatus> orderStatuses = null)
		{
			var statusesList = orderStatuses?.ToArray();
			var orders = uow.Session.Query<Order>()
				.Where(order => order.Client.Id == counterpartyId && order.OnlineOrder == null)
				.ToList();
			var result = new List<OrderDto>(orders.Count);

			foreach(var order in orders)
			{
				var dto = MapOrderWithoutOnlineOrder(uow, order, ratingAvailableFrom);

				if(statusesList != null && statusesList.Length > 0 && !statusesList.Contains(dto.OrderStatus))
				{
					continue;
				}

				result.Add(dto);
			}

			return result;
		}

		public IEnumerable<OrderDto> GetCounterpartyOnlineOrdersWithoutOrder(
			IUnitOfWork uow,
			int counterpartyId,
			DateTime ratingAvailableFrom,
			IEnumerable<ExternalOrderStatus> orderStatuses = null)
		{
			var statusesList = orderStatuses?.ToArray();
			var timer = uow.Session.Query<OnlineOrderTimers>().FirstOrDefault();
			var onlineOrders = uow.Session.Query<OnlineOrder>()
				.Where(onlineOrder => onlineOrder.Counterparty.Id == counterpartyId && !onlineOrder.Orders.Any())
				.ToList();
			var result = new List<OrderDto>(onlineOrders.Count);

			foreach(var onlineOrder in onlineOrders)
			{
				var dto = MapOnlineOrderWithoutOrder(uow, onlineOrder, timer, ratingAvailableFrom);

				if(statusesList != null && statusesList.Length > 0 && !statusesList.Contains(dto.OrderStatus))
				{
					continue;
				}

				result.Add(dto);
			}

			return result;
		}

		private static OrderDto MapOrderWithOnlineOrder(
			IUnitOfWork uow,
			Order order,
			OnlineOrder onlineOrder,
			OnlineOrderTimers timer,
			DateTime ratingAvailableFrom)
		{
			var orderStatus = MapOrderStatus(order.OrderStatus);
			var orderRating = GetOrderRatingByOnlineOrder(uow, onlineOrder.Id);

			return new OrderDto
			{
				OrderId = order.Id,
				OnlineOrderId = onlineOrder.Id,
				OrderStatus = orderStatus,
				DeliveryDate = order.DeliveryDate ?? default,
				CreatedDateTimeUtc = GetCreatedDateTimeUtc(order.CreateDate),
				OrderSum = GetOrderSum(order),
				DeliveryAddress = order.DeliveryPoint?.ShortAddress,
				DeliverySchedule = GetDeliverySchedule(order),
				RatingValue = orderRating?.Rating,
				IsRatingAvailable = IsRatingAvailable(order.CreateDate, ratingAvailableFrom, orderRating, orderStatus),
				IsNeedPay = CalculateNeedPay(onlineOrder, order, timer),
				DeliveryPointId = order.DeliveryPoint?.Id
			};
		}

		private static OrderDto MapOrderWithoutOnlineOrder(
			IUnitOfWork uow,
			Order order,
			DateTime ratingAvailableFrom)
		{
			var orderStatus = MapOrderStatus(order.OrderStatus);
			var orderRating = GetOrderRatingByOrder(uow, order.Id);

			return new OrderDto
			{
				OrderId = order.Id,
				OrderStatus = orderStatus,
				DeliveryDate = order.DeliveryDate ?? default,
				CreatedDateTimeUtc = GetCreatedDateTimeUtc(order.CreateDate),
				OrderSum = GetOrderSum(order),
				DeliveryAddress = order.DeliveryPoint?.ShortAddress,
				DeliverySchedule = GetDeliverySchedule(order),
				RatingValue = orderRating?.Rating,
				IsRatingAvailable = IsRatingAvailable(order.CreateDate, ratingAvailableFrom, orderRating, orderStatus),
				IsNeedPay = false,
				DeliveryPointId = order.DeliveryPoint?.Id
			};
		}

		private static OrderDto MapOnlineOrderWithoutOrder(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			OnlineOrderTimers timer,
			DateTime ratingAvailableFrom)
		{
			var orderStatus = MapOnlineOrderStatus(onlineOrder.OnlineOrderStatus);
			var orderRating = GetOrderRatingByOnlineOrder(uow, onlineOrder.Id);
			var ratingAvailable = onlineOrder.Created >= ratingAvailableFrom
				&& orderRating == null
				&& IsRatingAvailableStatus(orderStatus);

			return new OrderDto
			{
				OnlineOrderId = onlineOrder.Id,
				DeliveryDate = onlineOrder.DeliveryDate,
				CreatedDateTimeUtc = onlineOrder.Created.ToUniversalTime(),
				OrderStatus = orderStatus,
				DeliveryAddress = onlineOrder.DeliveryPoint?.ShortAddress,
				OrderSum = onlineOrder.OnlineOrderSum,
				DeliverySchedule = GetDeliverySchedule(onlineOrder),
				RatingValue = orderRating?.Rating,
				IsRatingAvailable = ratingAvailable,
				IsNeedPay = CalculateOnlineOrderNeedPay(onlineOrder, timer),
				DeliveryPointId = onlineOrder.DeliveryPointId
			};
		}

		private static OrderRating GetOrderRatingByOnlineOrder(IUnitOfWork uow, int onlineOrderId)
		{
			return uow.Session.Query<OrderRating>()
				.FirstOrDefault(rating => rating.OnlineOrder.Id == onlineOrderId);
		}

		private static OrderRating GetOrderRatingByOrder(IUnitOfWork uow, int orderId)
		{
			return uow.Session.Query<OrderRating>()
				.FirstOrDefault(rating => rating.Order.Id == orderId);
		}

		private static ExternalOrderStatus MapOrderStatus(OrderStatus orderStatus)
		{
			if(orderStatus == OrderStatus.Canceled
				|| orderStatus == OrderStatus.DeliveryCanceled
				|| orderStatus == OrderStatus.NotDelivered)
			{
				return ExternalOrderStatus.Canceled;
			}

			if(orderStatus == OrderStatus.Accepted || orderStatus == OrderStatus.InTravelList)
			{
				return ExternalOrderStatus.OrderPerformed;
			}

			if(orderStatus == OrderStatus.Shipped
				|| orderStatus == OrderStatus.Closed
				|| orderStatus == OrderStatus.UnloadingOnStock)
			{
				return ExternalOrderStatus.OrderCompleted;
			}

			if(orderStatus == OrderStatus.WaitForPayment)
			{
				return ExternalOrderStatus.WaitingForPayment;
			}

			if(orderStatus == OrderStatus.OnTheWay)
			{
				return ExternalOrderStatus.OrderDelivering;
			}

			if(orderStatus == OrderStatus.OnLoading)
			{
				return ExternalOrderStatus.OrderCollecting;
			}

			return ExternalOrderStatus.OrderProcessing;
		}

		private static ExternalOrderStatus MapOnlineOrderStatus(OnlineOrderStatus onlineOrderStatus)
		{
			if(onlineOrderStatus == OnlineOrderStatus.OrderPerformed)
			{
				return ExternalOrderStatus.OrderPerformed;
			}

			if(onlineOrderStatus == OnlineOrderStatus.Canceled)
			{
				return ExternalOrderStatus.Canceled;
			}

			return ExternalOrderStatus.OrderProcessing;
		}

		private static bool IsRatingAvailableStatus(ExternalOrderStatus orderStatus)
		{
			return orderStatus == ExternalOrderStatus.OrderCompleted
				|| orderStatus == ExternalOrderStatus.Canceled
				|| orderStatus == ExternalOrderStatus.OrderDelivering;
		}

		private static bool IsRatingAvailable(
			DateTime? createDate,
			DateTime ratingAvailableFrom,
			OrderRating orderRating,
			ExternalOrderStatus orderStatus)
		{
			return createDate.HasValue
				&& createDate >= ratingAvailableFrom
				&& orderRating == null
				&& IsRatingAvailableStatus(orderStatus);
		}

		private static decimal GetOrderSum(Order order)
		{
			var orderItemsSum = order.OrderItems?.Sum(item => item.ActualSum) ?? 0m;
			var orderDepositItemsSum = order.OrderDepositItems?.Sum(item => item.ActualSum) ?? 0m;

			return orderItemsSum - orderDepositItemsSum;
		}

		private static DateTimeOffset GetCreatedDateTimeUtc(DateTime? created)
		{
			return created.HasValue
				? DateTimeOffset.Parse(created.Value.ToString())
				: default(DateTimeOffset);
		}

		private static string GetDeliverySchedule(Order order)
		{
			if(order.IsFastDelivery)
			{
				return DeliverySchedule.FastDelivery;
			}

			return order.DeliverySchedule?.DeliveryTime;
		}

		private static string GetDeliverySchedule(OnlineOrder onlineOrder)
		{
			if(onlineOrder.DeliverySchedule != null && onlineOrder.IsFastDelivery)
			{
				return DeliverySchedule.FastDelivery;
			}

			return onlineOrder.DeliverySchedule?.DeliveryTime;
		}

		private static bool CalculateNeedPay(
			OnlineOrder onlineOrder,
			Order order,
			OnlineOrderTimers timer)
		{
			if(timer is null)
			{
				return false;
			}

			var isWithinPayTime = order.IsFastDelivery
				? (DateTime.Now - onlineOrder.Created).TotalSeconds < timer.PayTimeWithFastDelivery.TotalSeconds
				: (DateTime.Now - onlineOrder.Created).TotalSeconds < timer.PayTimeWithoutFastDelivery.TotalSeconds;

			return onlineOrder.OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment
				&& onlineOrder.OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				&& onlineOrder.OnlineOrderPaymentStatus == OnlineOrderPaymentStatus.UnPaid
				&& isWithinPayTime;
		}

		private static bool CalculateOnlineOrderNeedPay(
			OnlineOrder onlineOrder,
			OnlineOrderTimers timer)
		{
			if(timer is null)
			{
				return false;
			}

			var payTime = onlineOrder.IsFastDelivery
				? timer.PayTimeWithFastDelivery
				: timer.PayTimeWithoutFastDelivery;

			return onlineOrder.OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				&& onlineOrder.OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid
				&& (DateTime.Now - onlineOrder.Created).TotalSeconds < payTime.TotalSeconds;
		}

		public async Task<bool> IsClientHasNotCancelledOnlineOrdersFromSource(
			IUnitOfWork uow,
			Guid? externalCounterpartyId,
			int counterpartyId,
			Source source,
			CancellationToken cancellationToken = default)
		{
			var orderNotDeliveredStatuses = new[] { OrderStatus.Canceled, OrderStatus.DeliveryCanceled, OrderStatus.NotDelivered };

			//сначала проверяем не отмененные заказы на основе онлайнов от искомого клиента
			var onlineWithNotCancelledOrderByClientQuery =
				from order in uow.Session.Query<Order>()
				join onlineOrder in uow.Session.Query<OnlineOrder>()
					on order.OnlineOrder.Id equals onlineOrder.Id
				where
					onlineOrder.OnlineOrderStatus != OnlineOrderStatus.Canceled
					&& !orderNotDeliveredStatuses.Contains(order.OrderStatus)
					&& onlineOrder.Source == source
					&& order.Client.Id == counterpartyId

				select onlineOrder.Id;
			
			if(await onlineWithNotCancelledOrderByClientQuery.AnyAsync(cancellationToken))
			{
				return true;
			}
			
			//сначала проверяем не отмененные заказы на основе онлайнов от искомого пользователя
			var onlineWithNotCancelledOrderByExternalCounterpartyQuery =
				from order in uow.Session.Query<Order>()
				join onlineOrder in uow.Session.Query<OnlineOrder>()
					on order.OnlineOrder.Id equals onlineOrder.Id
				where
					onlineOrder.OnlineOrderStatus != OnlineOrderStatus.Canceled
					&& !orderNotDeliveredStatuses.Contains(order.OrderStatus)
					&& onlineOrder.Source == source
					&& onlineOrder.ExternalCounterpartyId != null
					&& onlineOrder.ExternalCounterpartyId == externalCounterpartyId

				select onlineOrder.Id;
			
			if(await onlineWithNotCancelledOrderByExternalCounterpartyQuery.AnyAsync(cancellationToken))
			{
				return true;
			}
			
			//Если не нашли значит их нет или они все отменены. Проверяем только онлайны
			var query =
				from onlineOrder in uow.Session.Query<OnlineOrder>()

				where
					onlineOrder.OnlineOrderStatus != OnlineOrderStatus.Canceled
					&& onlineOrder.Source == source
					&& (
						(onlineOrder.ExternalCounterpartyId != null
							&& onlineOrder.ExternalCounterpartyId == externalCounterpartyId)
						|| onlineOrder.CounterpartyId == counterpartyId)

				select onlineOrder.Id;
			
			return await query.AnyAsync(cancellationToken);
		}
	}
}
