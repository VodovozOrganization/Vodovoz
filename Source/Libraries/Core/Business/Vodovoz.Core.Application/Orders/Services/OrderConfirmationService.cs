using CustomerNotifications.Contracts;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Controllers;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Orders;
using Vodovoz.Services.Logistics;
using Vodovoz.Tools.CallTasks;
using VodovozBusiness.Controllers;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class OrderConfirmationService : IOrderConfirmationService
	{
		private readonly IFastDeliveryHandler _fastDeliveryHandler;
		private readonly ICallTaskWorker _callTaskWorker;
		private readonly IOrderDailyNumberController _orderDailyNumberController;
		private readonly IPaymentFromBankClientController _paymentFromBankClientController;
		private readonly IOrderContractUpdater _orderContractUpdater;
		private readonly INotificationPublisher<CustomerNotificationDomainEvent> _customerNotificationPublisher;
		private readonly IOrderSaleHandler _saleHandler;

		public OrderConfirmationService(
			IFastDeliveryHandler fastDeliveryHandler,
			ICallTaskWorker callTaskWorker,
			IOrderDailyNumberController orderDailyNumberController,
			IPaymentFromBankClientController paymentFromBankClientController,
			IOrderContractUpdater orderContractUpdater,
			INotificationPublisher<CustomerNotificationDomainEvent> customerNotificationPublisher,
			IOrderSaleHandler saleHandler
			)
		{
			_fastDeliveryHandler = fastDeliveryHandler ?? throw new ArgumentNullException(nameof(fastDeliveryHandler));
			_callTaskWorker = callTaskWorker ?? throw new ArgumentNullException(nameof(callTaskWorker));
			_orderDailyNumberController = orderDailyNumberController ?? throw new ArgumentNullException(nameof(orderDailyNumberController));
			_paymentFromBankClientController =
				paymentFromBankClientController ?? throw new ArgumentNullException(nameof(paymentFromBankClientController));
			_orderContractUpdater = orderContractUpdater ?? throw new ArgumentNullException(nameof(orderContractUpdater));
			_customerNotificationPublisher = customerNotificationPublisher ?? throw new ArgumentNullException(nameof(customerNotificationPublisher));
			_saleHandler = saleHandler ?? throw new ArgumentNullException(nameof(saleHandler));
		}

		public async Task<Result<bool>> TryAcceptOrderCreatedByOnlineOrderAsync(
			IUnitOfWork uow,
			Employee employee,
			Order order,
			IRouteListService routeListService,
			CancellationToken cancellationToken
		)
		{
			Result<bool> addingFastDeliveryOrderToRouteListResult = null;

			if(!order.SelfDelivery)
			{
				var fastDeliveryResult = await _fastDeliveryHandler.CheckFastDeliveryAsync(uow, order, cancellationToken);

				if(fastDeliveryResult.IsFailure)
				{
					return Result.Failure<bool>(fastDeliveryResult.Errors);
				}

				// Необходимо сделать асинхронным
				addingFastDeliveryOrderToRouteListResult = _fastDeliveryHandler.TryAddOrderToRouteList(
					uow,
					order,
					routeListService, 
					_callTaskWorker,
					employee);
				
				if(addingFastDeliveryOrderToRouteListResult.IsFailure)
				{
					return addingFastDeliveryOrderToRouteListResult;
				}
			}

			// Для нового автосозданного заказа с OrderId == 0 заранее подбираем договор и при необходимости
			// заменяем безкассовую организацию по форме оплаты, отключая повторный UpdateContract внутри SaveEntity
			_orderContractUpdater.UpdateContract(uow, order);
			var replaceOrganizationResult = _orderContractUpdater.TryReplaceOrganizationWithoutCashBoxByPaymentType(uow, order);

			if(replaceOrganizationResult.IsFailure)
			{
				return Result.Failure<bool>(replaceOrganizationResult.Errors);
			}

			AcceptOrder(uow, employee, order, needUpdateContract: false);

			if(addingFastDeliveryOrderToRouteListResult is null)
			{
				return Result.Success(false);
			}
			else
			{
				return addingFastDeliveryOrderToRouteListResult;
			}			
		}

		public void AcceptOrder(IUnitOfWork uow, Employee employee, Order order, bool needUpdateContract = true)
		{
			order.AcceptOrder(employee, _callTaskWorker, _saleHandler);
			order.SaveEntity(
				uow, 
				_orderContractUpdater, 
				employee, 
				_orderDailyNumberController, 
				_paymentFromBankClientController, 
				needUpdateContract
			);
		}
	}
}
