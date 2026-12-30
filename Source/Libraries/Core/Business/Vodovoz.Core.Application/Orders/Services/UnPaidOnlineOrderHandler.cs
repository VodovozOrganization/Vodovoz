using CustomerNotifications.Contracts;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.Errors.Orders;
using Vodovoz.Services.Logistics;
using VodovozBusiness.Factories;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class UnPaidOnlineOrderHandler : IUnPaidOnlineOrderHandler
	{
		private readonly ILogger<UnPaidOnlineOrderHandler> _logger;
		private readonly IOnlineOrderRepository _onlineOrderRepository;
		private readonly IOnlineOrderValidatorCreator _onlineOrderValidatorCreator;
		private readonly IOrderService _orderService;
		private readonly IRouteListService _routeListService;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _outboxNotificationPublisher;

		public UnPaidOnlineOrderHandler(
			ILogger<UnPaidOnlineOrderHandler> logger,
			IOnlineOrderRepository onlineOrderRepository,
			IOnlineOrderValidatorCreator onlineOrderValidatorCreator,
			IOrderService orderService,
			IRouteListService routeListService,
			IOutboxNotificationPublisher<CustomerNotificationDomainEvent> outboxNotificationPublisher
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_onlineOrderRepository = onlineOrderRepository ?? throw new ArgumentNullException(nameof(onlineOrderRepository));
			_onlineOrderValidatorCreator = onlineOrderValidatorCreator ?? throw new ArgumentNullException(nameof(onlineOrderValidatorCreator));
			_orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
			_routeListService = routeListService ?? throw new ArgumentNullException(nameof(routeListService));
			_outboxNotificationPublisher = outboxNotificationPublisher ?? throw new ArgumentNullException(nameof(outboxNotificationPublisher));
		}

		public async Task TryMoveToManualProcessingWaitingForPaymentOnlineOrders(IUnitOfWork uow, CancellationToken cancellationToken)
		{
			_logger.LogInformation("Проверяем онлайн заказы, ожидающих оплаты...");

			try
			{
				var waitingForPaymentOnlineOrders = _onlineOrderRepository.GetWaitingForPaymentOnlineOrders(uow);
				_logger.LogInformation("Найдено {WaitingForPaymentCount} онлайн заказов", waitingForPaymentOnlineOrders.Count());

				if(!waitingForPaymentOnlineOrders.Any())
				{
					return;
				}

				var onlineOrderTimers = uow.GetAll<OnlineOrderTimers>().FirstOrDefault();

				if(onlineOrderTimers is null)
				{
					_logger.LogWarning("Не найдены таймеры онлайн заказов");
					return;
				}

				foreach(var onlineOrder in waitingForPaymentOnlineOrders)
				{
					TransferToManualProcessing(uow, onlineOrder, onlineOrderTimers);
				}

				_logger.LogInformation("Сохраняем обработанные заказы");
				await uow.CommitAsync(cancellationToken);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при обработке онлайн заказов, ожидающих оплаты");
			}
		}

		public Result CanChangePaymentType(IUnitOfWork uow, OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				return Result.Failure(OnlineOrderErrors.OnlineOrderNotFound());
			}

			if(onlineOrder.OnlineOrderStatus != OnlineOrderStatus.WaitingForPayment)
			{
				return Result.Failure(OnlineOrderErrors.IsOnlineOrderNotWaitForPayment);
			}

			var onlineOrderTimers = uow.GetAll<OnlineOrderTimers>().FirstOrDefault();

			if(onlineOrderTimers is null)
			{
				_logger.LogWarning("Не найдены таймеры онлайн заказов");
				return Result.Failure(OnlineOrderErrors.IsOnlineOrderTimersEmpty);
			}

			var timeForPay = onlineOrder.IsFastDelivery
				? onlineOrderTimers.PayTimeWithFastDelivery
				: onlineOrderTimers.PayTimeWithoutFastDelivery;

			if((DateTime.Now - onlineOrder.Created).TotalSeconds >= timeForPay.TotalSeconds)
			{
				return Result.Failure(OnlineOrderErrors.HasTimeToPayOrderExpired);
			}
			
			if(onlineOrder.OnlineOrderPaymentStatus is OnlineOrderPaymentStatus.Paid)
			{
				return Result.Failure(OnlineOrderErrors.IsOnlineOrderPaid);
			}

			if(onlineOrder.OnlineOrderPaymentType != OnlineOrderPaymentType.PaidOnline)
			{
				return Result.Failure(OnlineOrderErrors.CantChangePaymentType);
			}
			
			return Result.Success();
		}
		
		public async Task ProcessPostPaymentOnlineOrderWithTemplate(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken
		)
		{
			var template = onlineOrder.Template;
			if(template is null)
			{
				throw new InvalidOperationException("Нельзя использовать этот метод для обработки онлайн заказа без шаблона!");
			}

			template.Status = OnlineOrderTemplateStatus.Active;
			await uow.SaveAsync(template, cancellationToken: cancellationToken);

			onlineOrder.ClearTimestamps();
			
			var validationResult = _onlineOrderValidatorCreator
				.Create(onlineOrder)
				.Validate(uow, true);

			if(validationResult.IsFailure)
			{
				_logger.LogInformation(
					"Не прошли валидацию онлайн заказа {OnlineOrderId}. На ручное...",
					onlineOrder.Id);
					
				await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
				return;
			}
				
			_logger.LogInformation("Проводим заказ на основе онлайн заказа {OnlineOrderId}", onlineOrder.Id);
			await _orderService.TryCreateOrderFromOnlineOrderAndAcceptAsync(
				uow,
				onlineOrder,
				_routeListService,
				cancellationToken
			);
			
			await uow.CommitAsync(cancellationToken);
		}

		private void TransferToManualProcessing(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			OnlineOrderTimers orderTimers)
		{
			const string message = "Заказ не был оплачен в отведенный срок";
			
			var timeToTransferInSeconds = 0d;
			var timeStamp = onlineOrder.Created;
			
			if(onlineOrder.IsFastDelivery)
			{
				timeToTransferInSeconds = orderTimers.TimeForTransferToManualProcessingWithFastDelivery.TotalSeconds;
			}
			else
			{
				if(onlineOrder.Template != null)
				{
					if(onlineOrder.Template.Status == OnlineOrderTemplateStatus.AwaitingPaymentToken)
					{
						timeToTransferInSeconds = orderTimers.TimeForTransferAutoOrderToManualProcessingFromPaying.TotalSeconds;

						if(onlineOrder.TemplatePayTimestamp != null)
						{
							timeStamp = onlineOrder.TemplatePayTimestamp.StartTime;
						}
					}
				}
				else
				{
					timeToTransferInSeconds = orderTimers.TimeForTransferToManualProcessingWithoutFastDelivery.TotalSeconds;
				}
			}
			
			if((DateTime.Now - timeStamp).TotalSeconds >= timeToTransferInSeconds)
			{
				var template = onlineOrder.Template;
				
				if(onlineOrder.OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid)
				{
					onlineOrder.ClearPaymentData();
					
					if(template != null)
					{
						onlineOrder.OnlineOrderPaymentStatus = OnlineOrderPaymentStatus.AutoOrderPaymentProblem;
					}
				}

				if(template != null)
				{
					if(template.Status == OnlineOrderTemplateStatus.AwaitingPaymentToken
						&& template.HasTokenProblem())
					{
						template.ToPaymentProblemAttention();

						if(template.PaymentByToken != null)
						{
							uow.Save(template.PaymentByToken);
						}
						
						uow.Save(template);
					}
				}
				
				onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;
				onlineOrder.ClearTimestamps();
				var currentUnPaidReason = onlineOrder.UnPaidReason;
				onlineOrder.UnPaidReason = string.IsNullOrWhiteSpace(currentUnPaidReason)
					? $"\n{message}"
					: $"\n{message}. Причина: {currentUnPaidReason}";
				
				_logger.LogInformation("Переводим на ручное онлайн заказ №{WaitingForPaymentOrderId}", onlineOrder.Id);
				uow.SaveAsync(onlineOrder);
			}
		}

		public async Task SendWaitingForPaymentNotificationsAsync(IUnitOfWork uow, CancellationToken cancellationToken)
		{
			_logger.LogInformation("Проверяем онлайн заказы, ожидающих оплаты для уведомлений...");

			try
			{
				var waitingForPaymentOnlineOrders = _onlineOrderRepository.GetWaitingForPaymentOnlineOrders(uow);
				_logger.LogInformation("Найдено {WaitingForPaymentCount} онлайн заказов для уведомлений", waitingForPaymentOnlineOrders.Count());

				if(!waitingForPaymentOnlineOrders.Any())
				{
					return;
				}

				var onlineOrderTimers = uow.GetAll<OnlineOrderTimers>().FirstOrDefault();

				if(onlineOrderTimers is null)
				{
					_logger.LogWarning("Не найдены таймеры онлайн заказов");

					return;
				}

				foreach(var onlineOrder in waitingForPaymentOnlineOrders)
				{
					var isNotified = await TryNotifyCustomerAboutWaitingForPayment(
						uow, onlineOrder, onlineOrderTimers.TimeForWaitingBeforeSendPaymentNotification, cancellationToken);
					
					if(isNotified)
					{
						await uow.CommitAsync(cancellationToken);
						_logger.LogInformation("Уведомление клиенту о неоплаченном онлайн заказе №{OnlineOrderId} поставлено в очередь на отправку", onlineOrder.Id);
					}
					else
					{
						_logger.LogInformation("Уведомление клиенту о неоплаченном онлайн заказе №{OnlineOrderId} не требует отправки", onlineOrder.Id);
					}					
				}				
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при обработке онлайн заказов, ожидающих оплаты для уведомлений");
			}
		}

		private async Task<bool> TryNotifyCustomerAboutWaitingForPayment(
			IUnitOfWork unitOfWork,
			OnlineOrder onlineOrder,
			TimeSpan timeForWaitingBeforeSendPaymentNotification,
			CancellationToken cancellationToken
			)
		{
			if(onlineOrder == null)
			{  
				return false;
			}

			var needNotification = onlineOrder.Created < DateTime.Now - timeForWaitingBeforeSendPaymentNotification;

			if(!needNotification)
			{
				return false;
			}

			var customerOrderAwaitingPaymentEvent = new CustomerNotificationDomainEvent(
				CustomerNotificationEventType.OrderAwaitingPayment,
				onlineOrder.Source,
				onlineOrder.Id
				);

			return await _outboxNotificationPublisher.TryPublishAsync(unitOfWork, customerOrderAwaitingPaymentEvent, cancellationToken);
		}
		
		private async Task SaveOnlineOrder(IUnitOfWork uow, OnlineOrder onlineOrder, CancellationToken cancellationToken)
		{
			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}
	}
}
