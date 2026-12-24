using System;
using System.Collections.Generic;
using System.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace Vodovoz.EntityRepositories.Orders
{
	public class OnlineOrderRepository : IOnlineOrderRepository
	{
	public OnlineOrder GetOnlineOrderByExternalId(IUnitOfWork uow, Guid externalId)
		{
			var onlineOrders = from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.ExternalOrderId == externalId
				select onlineOrder;

			return onlineOrders.FirstOrDefault();
		}
		
		public IEnumerable<OnlineOrder> GetOnlineOrdersDuplicates(
			IUnitOfWork uow, OnlineOrder currentOnlineOrder, DateTime? createdAt = null)
		{
			var onlineOrders = from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.CounterpartyId != null
					&& onlineOrder.CounterpartyId == currentOnlineOrder.CounterpartyId
					&& onlineOrder.DeliveryPointId == currentOnlineOrder.DeliveryPointId
					&& onlineOrder.DeliveryDate == currentOnlineOrder.DeliveryDate
					&& onlineOrder.DeliveryScheduleId == currentOnlineOrder.DeliveryScheduleId
					&& onlineOrder.OnlineOrderSum == currentOnlineOrder.OnlineOrderSum
				select onlineOrder;

			return createdAt.HasValue
				? onlineOrders.Where(o => o.Created.Date >= createdAt.Value.Date).ToList()
				: onlineOrders.ToList();
		}

		public OnlineOrder GetOnlineOrderById(IUnitOfWork uow, int onlineOrderId)
		{
			var onlineOrders = from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.Id == onlineOrderId
				select onlineOrder;

			return onlineOrders.FirstOrDefault();
		}

		public IEnumerable<OnlineOrder> GetWaitingForPaymentOnlineOrders(IUnitOfWork uow)
		{
			var onlineOrders = from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment
				select onlineOrder;

			return onlineOrders.ToList();
		}

		/// <inheritdoc/>
		public bool OnlineOrderExists(IUnitOfWork uow, int onlineOderId)
		{
			var onlineOrders =
				from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.Id == onlineOderId
				select onlineOrder.Id;
			
			return onlineOrders.Any();
		}

		/// <inheritdoc/>
		public bool OnlineOrderFromCounterparty(IUnitOfWork uow, int onlineOrderId, int? counterpartyId)
		{
			var onlineOrders =
				from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.Id == onlineOrderId
					&& onlineOrder.CounterpartyId == counterpartyId
				select onlineOrder.Id;
			
			return onlineOrders.Any();
		}

		public bool IsAutoOrderEnabled(IUnitOfWork uow, int onlineOrderId)
		{
			var onlineOrders =
				from onlineOrder in uow.Session.Query<OnlineOrderV2>()
				where onlineOrder.Id == onlineOrderId
					&& onlineOrder.IsAutoOrderEnabled
				select onlineOrder.Id;
			
			return onlineOrders.Any();
		}

		public DateTime GetOnlineOrderDeliveryDate(IUnitOfWork uow, int onlineOrderId)
		{
			var deliveryDate =
				from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.Id == onlineOrderId
				select onlineOrder.DeliveryDate;
			
			return deliveryDate.FirstOrDefault();
		}

		public IEnumerable<OnlineOrder> GetPendingAutoOrderSettingsOnlineOrders(IUnitOfWork uow)
		{
			var onlineOrders = from onlineOrder in uow.Session.Query<OnlineOrder>()
				where onlineOrder.OnlineOrderStatus == OnlineOrderStatus.PendingAutoOrderSettings
				select onlineOrder;

			return onlineOrders.ToList();
		}

		/// <inheritdoc/>
		public IEnumerable<int> GetOnlineOrderIdsForAutoCharge(IUnitOfWork uow, int candidateHorizonDays, DateTime today)
		{
			var horizonEnd = today.Date.AddDays(candidateHorizonDays);

			var onlineOrderIds = from onlineOrder in uow.Session.Query<OnlineOrder>()
				join template in uow.Session.Query<OnlineOrderTemplate>()
					on onlineOrder.Template equals template
				where (template.Status == OnlineOrderTemplateStatus.Active
					|| template.Status == OnlineOrderTemplateStatus.Paused)
					&& (template.PaymentType == OnlineOrderTemplatePaymentType.PaidOnline
						|| template.PaymentType == OnlineOrderTemplatePaymentType.Sbp)
					&& onlineOrder.OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid
					&& onlineOrder.OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.AutoOrderPaymentProblem
					&& onlineOrder.OnlineOrderStatus == OnlineOrderStatus.AutoOrderDeductionFunds
					&& onlineOrder.DeliveryDate >= today
					&& onlineOrder.DeliveryDate <= horizonEnd
					&& (from paymentByToken in uow.Session.Query<OnlinePaymentByToken>()
						where paymentByToken.OnlineOrderTemplateId == template.Id
							&& paymentByToken.Token != null
							&& paymentByToken.Token != string.Empty
							&& paymentByToken.State != TokenState.Problem
						select paymentByToken.Id).Any()
				select onlineOrder.Id;

			return onlineOrderIds.ToList();
		}
	}
}
