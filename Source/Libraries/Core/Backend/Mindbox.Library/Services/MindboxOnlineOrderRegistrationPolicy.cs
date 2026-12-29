using System;
using System.Collections.Generic;
using System.Linq;
using Mindbox.Library;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Правила регистрации онлайн-заказа с бонусами в Mindbox
	/// </summary>
	public static class MindboxOnlineOrderRegistrationPolicy
	{
		/// <summary>
		/// Обнуляет бонусы дублирующего онлайн-заказа и строк, возвращая суммы без бонусной скидки
		/// </summary>
		public static void ResetBonuses(OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			var bonusesWrittenOff = onlineOrder.BonusesWrittenOff;

			onlineOrder.OnlineOrderSum += bonusesWrittenOff;
			onlineOrder.BonusesWrittenOff = 0;
			onlineOrder.BonusesToEarn = null;
			onlineOrder.MindboxTransactionId = null;
			onlineOrder.MindboxOrderId = null;
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Unknown;
			onlineOrder.MindboxSnapshot = null;
			onlineOrder.MindboxSnapshotUpdatedAt = null;
			onlineOrder.MindboxLastChangeAt = null;
			onlineOrder.MindboxSyncRequestedAt = null;
			onlineOrder.MindboxAttempts = 0;
			onlineOrder.BonusesAvailable = false;
			onlineOrder.MindboxLastError = null;
			onlineOrder.MindboxLastHttpStatusCode = null;
			onlineOrder.MindboxLastStatus = null;
			onlineOrder.MindboxLastErrorId = null;
			onlineOrder.AwaitingClientSince = null;

			foreach(var item in onlineOrder.OnlineOrderItems)
			{
				var itemBonusesWrittenOff = item.BonusesWrittenOff;
				item.BonusesWrittenOff = 0;
				item.CurrentSum += itemBonusesWrittenOff;
			}

			if(onlineOrder is OnlineOrderV2 onlineOrderV2)
			{
				foreach(var promoSet in onlineOrderV2.PromoSets)
				{
					promoSet.BonusesWrittenOff = 0;
				}
			}
		}

		/// <summary>
		/// Проверяет, можно ли возобновить регистрацию существующего онлайн-заказа с бонусами
		/// </summary>
		public static bool CanResumeBonusRegistration(OnlineOrder onlineOrder, int requestedBonuses)
		{
			if(onlineOrder is null
				|| requestedBonuses <= 0
				|| onlineOrder.BonusesWrittenOff <= 0
				|| onlineOrder.OnlineOrderStatus == OnlineOrderStatus.Canceled)
			{
				return false;
			}

			if(!onlineOrder.AreBonusesWrittenOffConfirmed)
			{
				return true;
			}

			return onlineOrder.OnlineOrderStatus == OnlineOrderStatus.New
				&& (onlineOrder.Orders is null || !onlineOrder.Orders.Any());
		}

		/// <summary>
		/// Проверяет, можно ли снять неподтверждённые бонусы и продолжить оформление без них
		/// </summary>
		public static bool CanResumeWithoutBonuses(OnlineOrder onlineOrder, int requestedBonuses)
		{
			if(onlineOrder is null
				|| requestedBonuses != 0
				|| onlineOrder.BonusesWrittenOff <= 0
				|| onlineOrder.OnlineOrderStatus == OnlineOrderStatus.Canceled)
			{
				return false;
			}

			return !onlineOrder.AreBonusesWrittenOffConfirmed;
		}

		/// <summary>
		/// Проверяет, можно ли автоматически отменить заказ, не дождавшийся клиента
		/// </summary>
		public static bool CanAutoCancelAwaitingClientOrder(OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				return false;
			}

			return onlineOrder.OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid
				&& (onlineOrder.Orders is null || !onlineOrder.Orders.Any());
		}

		/// <summary>
		/// Переносит подтверждённые бонусы на уже существующие активные ERP-заказы
		/// </summary>
		/// <returns>Признак изменения хотя бы одной строки ERP-заказа</returns>
		public static bool ApplyConfirmedBonusesToLinkedOrders(OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			if(!onlineOrder.AreBonusesWrittenOffConfirmed)
			{
				return false;
			}

			var undeliveryStatuses = OrderEntity.GetUndeliveryStatuses();
			var linkedOrders = onlineOrder.Orders?
				.Where(order => order != null && !undeliveryStatuses.Contains(order.OrderStatus))
				.ToList() ?? new List<Order>();

			if(linkedOrders.Count == 0)
			{
				return false;
			}

			var changed = false;
			var promoSetBonuses = (onlineOrder as OnlineOrderV2)?.PromoSets
				?.Where(promoSet => promoSet != null && promoSet.BonusesWrittenOff > 0)
				.GroupBy(promoSet => promoSet.Id.ToString())
				.ToDictionary(group => group.Key, group => group.Sum(promoSet => promoSet.BonusesWrittenOff))
				?? new Dictionary<string, int>();

			foreach(var order in linkedOrders)
			{
				foreach(var orderItem in order.OrderItems.Where(orderItem => orderItem != null))
				{
					var allocations = orderItem.MindboxAllocations?
						.Where(allocation => allocation != null)
						.ToList();

					if(allocations == null || allocations.Count == 0)
					{
						continue;
					}

					var allocatedBonuses = allocations.Sum(allocation => allocation.BonusesWrittenOff);

					if(allocatedBonuses > 0 && orderItem.BonusesWrittenOff <= 0)
					{
						orderItem.BonusesWrittenOff = allocatedBonuses;
						changed = true;
					}
				}

				var promoSetItems = order.OrderItems
					.Where(orderItem => orderItem != null
						&& orderItem.PromoSet != null
						&& !string.IsNullOrWhiteSpace(orderItem.MindboxLineId)
						&& promoSetBonuses.ContainsKey(orderItem.MindboxLineId)
						&& (orderItem.MindboxAllocations is null || !orderItem.MindboxAllocations.Any()))
					.GroupBy(orderItem => orderItem.MindboxLineId);

				foreach(var promoSetGroup in promoSetItems)
				{
					var items = promoSetGroup.ToList();

					if(items.Any(orderItem => orderItem.BonusesWrittenOff > 0))
					{
						continue;
					}

					var bonusesWrittenOff = promoSetBonuses[promoSetGroup.Key];
					var weights = items.ToDictionary(
						orderItem => orderItem,
						orderItem => Math.Max(0m, orderItem.Price * orderItem.CurrentCount - orderItem.DiscountMoney));
					var totalWeight = weights.Values.Sum();
					var remaining = bonusesWrittenOff;

					for(var i = 0; i < items.Count; i++)
					{
						var orderItem = items[i];
						var bonus = i == items.Count - 1
							? remaining
							: totalWeight > 0
								? (int)Math.Round(bonusesWrittenOff * weights[orderItem] / totalWeight, MidpointRounding.AwayFromZero)
								: 0;

						bonus = Math.Min(bonus, remaining);

						if(bonus > 0)
						{
							orderItem.BonusesWrittenOff = bonus;
							changed = true;
						}

						remaining -= bonus;
					}
				}
			}

			return changed;
		}

		/// <summary>
		/// Проверяет, подтверждена ли отмена заказа в Mindbox
		/// </summary>
		public static bool IsCancellationConfirmed(MindboxOperationResult cancelResult)
		{
			return cancelResult != null
				&& (cancelResult.IsSuccess
					|| string.Equals(
						cancelResult.Status,
						nameof(MindboxResponseStatus.TransactionAlreadyProcessed),
						StringComparison.OrdinalIgnoreCase));
		}
	}
}
