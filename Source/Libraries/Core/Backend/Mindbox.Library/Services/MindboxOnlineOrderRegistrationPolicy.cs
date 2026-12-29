using System;
using System.Linq;
using Mindbox.Library;
using Vodovoz.Core.Domain.Clients.Mindbox;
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
			return onlineOrder != null
				&& requestedBonuses > 0
				&& onlineOrder.BonusesWrittenOff > 0
				&& onlineOrder.OnlineOrderStatus == OnlineOrderStatus.New
				&& (onlineOrder.Orders is null || !onlineOrder.Orders.Any());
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
