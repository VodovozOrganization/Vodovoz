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
			// MindboxState — HasOne без lazy-загрузки: подтягиваем его вместе с OnlineOrder,
			// иначе NHibernate делает отдельный SELECT на каждый онлайн-заказ.
			var orders = uow.Session.Query<Order>()
				.Where(order => order.Client.Id == counterpartyId && order.OnlineOrder != null)
				.Fetch(order => order.OnlineOrder)
				.ThenFetch(onlineOrder => onlineOrder.MindboxState)
				.Fetch(order => order.DeliveryPoint)
				.Fetch(order => order.DeliverySchedule)
				.ToList();

			if(orders.Count == 0)
			{
				return new List<OrderDto>();
			}

			var orderIds = orders.Select(order => order.Id).ToArray();
			var onlineOrderIds = orders
				.Where(order => order.OnlineOrder != null)
				.Select(order => order.OnlineOrder.Id)
				.Distinct()
				.ToArray();
			var orderSums = GetOrderSums(uow, orderIds);
			var orderRatings = GetOrderRatingsByOnlineOrderIds(uow, onlineOrderIds);
			var result = new List<OrderDto>(orders.Count);

			foreach(var order in orders)
			{
				var onlineOrder = order.OnlineOrder;

				if(onlineOrder is null)
				{
					continue;
				}

				orderSums.TryGetValue(order.Id, out var orderSum);
				orderRatings.TryGetValue(onlineOrder.Id, out var orderRating);

				var dto = MapOrderWithOnlineOrder(
					order,
					onlineOrder,
					timer,
					ratingAvailableFrom,
					orderRating,
					orderSum);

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
				.Fetch(order => order.DeliveryPoint)
				.Fetch(order => order.DeliverySchedule)
				.ToList();

			if(orders.Count == 0)
			{
				return new List<OrderDto>();
			}

			var orderIds = orders.Select(order => order.Id).ToArray();
			var orderSums = GetOrderSums(uow, orderIds);
			var orderRatings = GetOrderRatingsByOrderIds(uow, orderIds);
			var result = new List<OrderDto>(orders.Count);

			foreach(var order in orders)
			{
				orderSums.TryGetValue(order.Id, out var orderSum);
				orderRatings.TryGetValue(order.Id, out var orderRating);

				var dto = MapOrderWithoutOnlineOrder(
					order,
					ratingAvailableFrom,
					orderRating,
					orderSum);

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
			// MindboxState — HasOne без lazy-загрузки: подтягиваем его вместе с OnlineOrder,
			// иначе NHibernate делает отдельный SELECT на каждый онлайн-заказ.
			var onlineOrders = uow.Session.Query<OnlineOrder>()
				.Where(onlineOrder => onlineOrder.Counterparty.Id == counterpartyId && !onlineOrder.Orders.Any())
				.Fetch(onlineOrder => onlineOrder.MindboxState)
				.Fetch(onlineOrder => onlineOrder.DeliveryPoint)
				.Fetch(onlineOrder => onlineOrder.DeliverySchedule)
				.ToList();

			if(onlineOrders.Count == 0)
			{
				return new List<OrderDto>();
			}

			var onlineOrderIds = onlineOrders.Select(onlineOrder => onlineOrder.Id).ToArray();
			var orderRatings = GetOrderRatingsByOnlineOrderIds(uow, onlineOrderIds);
			var result = new List<OrderDto>(onlineOrders.Count);

			foreach(var onlineOrder in onlineOrders)
			{
				orderRatings.TryGetValue(onlineOrder.Id, out var orderRating);

				var dto = MapOnlineOrderWithoutOrder(
					onlineOrder,
					timer,
					ratingAvailableFrom,
					orderRating);

				if(statusesList != null && statusesList.Length > 0 && !statusesList.Contains(dto.OrderStatus))
				{
					continue;
				}

				result.Add(dto);
			}

			return result;
		}

		private static OrderDto MapOrderWithOnlineOrder(
			Order order,
			OnlineOrder onlineOrder,
			OnlineOrderTimers timer,
			DateTime ratingAvailableFrom,
			OrderRating orderRating,
			decimal orderSum)
		{
			var orderStatus = MapOrderStatus(order.OrderStatus);

			return new OrderDto
			{
				OrderId = order.Id,
				OnlineOrderId = onlineOrder.Id,
				OrderStatus = orderStatus,
				DeliveryDate = order.DeliveryDate ?? default,
				CreatedDateTimeUtc = GetCreatedDateTimeUtc(order.CreateDate),
				OrderSum = orderSum,
				DeliveryAddress = order.DeliveryPoint?.ShortAddress,
				DeliverySchedule = GetDeliverySchedule(order),
				RatingValue = orderRating?.Rating,
				IsRatingAvailable = IsRatingAvailable(order.CreateDate, ratingAvailableFrom, orderRating, orderStatus),
				IsNeedPay = CalculateNeedPay(onlineOrder, order, timer),
				DeliveryPointId = order.DeliveryPoint?.Id
			};
		}

		private static OrderDto MapOrderWithoutOnlineOrder(
			Order order,
			DateTime ratingAvailableFrom,
			OrderRating orderRating,
			decimal orderSum)
		{
			var orderStatus = MapOrderStatus(order.OrderStatus);

			return new OrderDto
			{
				OrderId = order.Id,
				OrderStatus = orderStatus,
				DeliveryDate = order.DeliveryDate ?? default,
				CreatedDateTimeUtc = GetCreatedDateTimeUtc(order.CreateDate),
				OrderSum = orderSum,
				DeliveryAddress = order.DeliveryPoint?.ShortAddress,
				DeliverySchedule = GetDeliverySchedule(order),
				RatingValue = orderRating?.Rating,
				IsRatingAvailable = IsRatingAvailable(order.CreateDate, ratingAvailableFrom, orderRating, orderStatus),
				IsNeedPay = false,
				DeliveryPointId = order.DeliveryPoint?.Id
			};
		}

		private static OrderDto MapOnlineOrderWithoutOrder(
			OnlineOrder onlineOrder,
			OnlineOrderTimers timer,
			DateTime ratingAvailableFrom,
			OrderRating orderRating)
		{
			var orderStatus = MapOnlineOrderStatus(onlineOrder.OnlineOrderStatus);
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

		private static Dictionary<int, OrderRating> GetOrderRatingsByOnlineOrderIds(
			IUnitOfWork uow,
			int[] onlineOrderIds)
		{
			if(onlineOrderIds is null || onlineOrderIds.Length == 0)
			{
				return new Dictionary<int, OrderRating>();
			}

			return uow.Session.Query<OrderRating>()
				.Fetch(rating => rating.OnlineOrder)
				.Where(rating => onlineOrderIds.Contains(rating.OnlineOrder.Id))
				.ToList()
				.GroupBy(rating => rating.OnlineOrder.Id)
				.ToDictionary(group => group.Key, group => group.OrderBy(rating => rating.Id).First());
		}

		private static Dictionary<int, OrderRating> GetOrderRatingsByOrderIds(
			IUnitOfWork uow,
			int[] orderIds)
		{
			if(orderIds is null || orderIds.Length == 0)
			{
				return new Dictionary<int, OrderRating>();
			}

			return uow.Session.Query<OrderRating>()
				.Fetch(rating => rating.Order)
				.Where(rating => orderIds.Contains(rating.Order.Id))
				.ToList()
				.GroupBy(rating => rating.Order.Id)
				.ToDictionary(group => group.Key, group => group.OrderBy(rating => rating.Id).First());
		}

		private static Dictionary<int, decimal> GetOrderSums(
			IUnitOfWork uow,
			int[] orderIds)
		{
			if(orderIds is null || orderIds.Length == 0)
			{
				return new Dictionary<int, decimal>();
			}

			// ActualSum у позиций заказа вычисляемое, поэтому выбираем исходные поля
			// и повторяем расчёт суммы в памяти.
			const string orderItemsSumQuery = @"
				select
					item.Order.Id,
					item.Price,
					item.Count,
					item.ActualCount,
					item.DiscountMoney,
					item.BonusesWrittenOff
				from OrderItem item
				where item.Order.Id in (:orderIds)";

			var orderItemsSums = uow.Session
				.CreateQuery(orderItemsSumQuery)
				.SetParameterList("orderIds", orderIds)
				.List<object[]>()
				.Select(row => new
				{
					OrderId = (int)row[0],
					Sum = GetOrderItemActualSum(
						(decimal)row[1],
						(decimal)row[2],
						(decimal?)row[3],
						(decimal)row[4],
						(int)row[5])
				})
				.GroupBy(item => item.OrderId)
				.ToDictionary(group => group.Key, group => group.Sum(item => item.Sum));

			const string orderDepositItemsSumQuery = @"
				select
					item.Order.Id,
					item.Deposit,
					item.Count,
					item.ActualCount
				from OrderDepositItem item
				where item.Order.Id in (:orderIds)";

			var orderDepositItemsSums = uow.Session
				.CreateQuery(orderDepositItemsSumQuery)
				.SetParameterList("orderIds", orderIds)
				.List<object[]>()
				.Select(row => new
				{
					OrderId = (int)row[0],
					Sum = GetOrderDepositItemActualSum(
						(decimal)row[1],
						(int)row[2],
						(int?)row[3])
				})
				.GroupBy(item => item.OrderId)
				.ToDictionary(group => group.Key, group => group.Sum(item => item.Sum));

			return orderIds.ToDictionary(
				orderId => orderId,
				orderId => (orderItemsSums.TryGetValue(orderId, out var orderItemsSum) ? orderItemsSum : 0m)
					- (orderDepositItemsSums.TryGetValue(orderId, out var orderDepositItemsSum) ? orderDepositItemsSum : 0m));
		}

		private static decimal GetOrderItemActualSum(
			decimal price,
			decimal count,
			decimal? actualCount,
			decimal discountMoney,
			int bonusesWrittenOff)
		{
			var currentCount = actualCount ?? count;
			var sum = Math.Round(price * currentCount - discountMoney, 2);
			var actualSum = currentCount > 0
				? Math.Round(sum - bonusesWrittenOff, 2)
				: sum;

			return Math.Max(0, actualSum);
		}

		private static decimal GetOrderDepositItemActualSum(
			decimal deposit,
			int count,
			int? actualCount)
		{
			return Math.Round(deposit * (actualCount ?? count), 2);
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
