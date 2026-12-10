using CustomerNotifications.Contracts;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.Errors.Orders;
using Vodovoz.Core.Application.Payments.RecurrentPayments;
using Vodovoz.Extensions;
using Vodovoz.Services.Logistics;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Factories;
using VodovozBusiness.Services.Orders;
using VodovozBusiness.Services.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Orders.Services
{
	public class UnPaidOnlineOrderHandler : IUnPaidOnlineOrderHandler
	{
		private readonly ILogger<UnPaidOnlineOrderHandler> _logger;
		private readonly IOrderSettings _orderSettings;
		private readonly IOnlineOrderRepository _onlineOrderRepository;
		private readonly IOrderRepository _orderRepository;
		private readonly IOrderOnlinePaymentAcceptanceHandler _onlinePaymentAcceptanceHandler;
		private readonly IOnlineOrderValidatorCreator _onlineOrderValidatorCreator;
		private readonly IOrderService _orderService;
		private readonly IRouteListService _routeListService;
		private readonly ICustomerOrderTransferService _orderTransferLogicService;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _outboxNotificationPublisher;
		private readonly IRecurrentPaymentBindingService _recurrentPaymentBindingService;
		private readonly IRecurrentPaymentChargeService _recurrentPaymentChargeService;

		public UnPaidOnlineOrderHandler(
			ILogger<UnPaidOnlineOrderHandler> logger,
			IOrderSettings orderSettings,
			IOnlineOrderRepository onlineOrderRepository,
			IOrderRepository orderRepository,
			IOrderOnlinePaymentAcceptanceHandler onlinePaymentAcceptanceHandler,
			IOnlineOrderValidatorCreator onlineOrderValidatorCreator,
			IOrderService orderService,
			IRouteListService routeListService,
			ICustomerOrderTransferService orderTransferLogicService,
			IOutboxNotificationPublisher<CustomerNotificationDomainEvent> outboxNotificationPublisher,
			IRecurrentPaymentBindingService recurrentPaymentBindingService,
			IRecurrentPaymentChargeService recurrentPaymentChargeService
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_orderSettings = orderSettings ?? throw new ArgumentNullException(nameof(orderSettings));
			_onlineOrderRepository = onlineOrderRepository ?? throw new ArgumentNullException(nameof(onlineOrderRepository));
			_orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
			_onlinePaymentAcceptanceHandler =
				onlinePaymentAcceptanceHandler ?? throw new ArgumentNullException(nameof(onlinePaymentAcceptanceHandler));
			_onlineOrderValidatorCreator = onlineOrderValidatorCreator ?? throw new ArgumentNullException(nameof(onlineOrderValidatorCreator));
			_orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
			_routeListService = routeListService ?? throw new ArgumentNullException(nameof(routeListService));
			_orderTransferLogicService = orderTransferLogicService ?? throw new ArgumentNullException(nameof(orderTransferLogicService));
			_outboxNotificationPublisher = outboxNotificationPublisher ?? throw new ArgumentNullException(nameof(outboxNotificationPublisher));
			_recurrentPaymentBindingService = recurrentPaymentBindingService ?? throw new ArgumentNullException(nameof(recurrentPaymentBindingService));
			_recurrentPaymentChargeService = recurrentPaymentChargeService ?? throw new ArgumentNullException(nameof(recurrentPaymentChargeService));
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
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.OnlineOrderNotFound());
			}

			if(onlineOrder.OnlineOrderStatus != OnlineOrderStatus.WaitingForPayment)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOnlineOrderNotWaitForPayment);
			}

			var onlineOrderTimers = uow.GetAll<OnlineOrderTimers>().FirstOrDefault();

			if(onlineOrderTimers is null)
			{
				_logger.LogWarning("Не найдены таймеры онлайн заказов");
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOnlineOrderTimersEmpty);
			}

			var timeForPay = onlineOrder.IsFastDelivery
				? onlineOrderTimers.PayTimeWithFastDelivery
				: onlineOrderTimers.PayTimeWithoutFastDelivery;

			if((DateTime.Now - onlineOrder.Created).TotalSeconds >= timeForPay.TotalSeconds)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.HasTimeToPayOrderExpired);
			}
			
			if(onlineOrder.OnlineOrderPaymentStatus is OnlineOrderPaymentStatus.Paid)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOnlineOrderPaid);
			}

			if(onlineOrder.OnlineOrderPaymentType != OnlineOrderPaymentType.PaidOnline)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.CantChangePaymentType);
			}
			
			return Result.Success();
		}

		public async Task<Result> TryUpdateOrderAsync(
			IUnitOfWork uow,
			IEnumerable<Order> orders,
			OnlineOrder onlineOrder,
			DeliverySchedule deliverySchedule,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken)
		{
			if(onlineOrder is null)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.OnlineOrderNotFound());
			}
			
			var recurrentPaymentValidationResult = ValidateRecurrentPayment(onlineOrder, data.RecurrentPayment);

			if(recurrentPaymentValidationResult.IsFailure)
			{
				return Result.Failure(recurrentPaymentValidationResult.Errors);
			}
			
			if(data.PaymentStatus is OnlineOrderPaymentStatus.Paid && !data.OnlinePayment.HasValue)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.OnlineOrderIsPaidButOnlinePaymentIsEmpty);
			}
			
			if(data.DeliveryScheduleId.HasValue && deliverySchedule is null)
			{
				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsUnknownDeliverySchedule);
			}
			
			if(onlineOrder.OnlineOrderPaymentStatus is OnlineOrderPaymentStatus.Paid)
			{
				return await TryUpdatePaidOnlineOrder(uow, orders, onlineOrder, deliverySchedule, data, cancellationToken);
			}
			else
			{
				if(data.PaymentStatus is OnlineOrderPaymentStatus.Paid)
				{
					await TryNotifyCustomerAboutOrderPaidAsync(uow, data, cancellationToken);
				}

				if(orders.Any())
				{
					return await TryUpdateUnPaidOnlineOrderWithOrders(uow, orders, onlineOrder, data, deliverySchedule, cancellationToken);
				}
				
				if(onlineOrder.OnlineOrderStatus is OnlineOrderStatus.Canceled
					&& data.PaymentStatus is OnlineOrderPaymentStatus.Paid)
				{
					//TODO-6115 что делаем в такой ситуации при автозаказе?
					//TODO-6115 По идее надо обнулять рекуррентный платеж и возвращать деньги
					onlineOrder.UpdateOnlineOrderPaymentData(
						uow,
						data.OnlineOrderPaymentType,
						data.OnlinePaymentSource,
						data.PaymentStatus,
						data.UnPaidReason,
						data.OnlinePayment,
						data.RecurrentPayment
						);

					if(data.RecurrentPayment != null
						&& onlineOrder.Template != null)
					{
						// TODO-6115 отменяем платеж и возвращаем деньги
					}
					
					await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
					return Result.Success();
				}
				
				if(onlineOrder.EmployeeWorkWith != null
					&& onlineOrder.Template is null)
				{
					return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOrderAlreadyProcessingAndCannotChanged);
				}
			}
			
			_logger.LogInformation("Полностью обновляем онлайн заказ {OnlineOrderId}", onlineOrder.Id);
			onlineOrder.UpdateOnlineOrder(uow, deliverySchedule, data);

			if(onlineOrder.OnlineOrderStatus is OnlineOrderStatus.New
				&& onlineOrder.EmployeeWorkWith is null
				&& !orders.Any())
			{
				if(!string.IsNullOrEmpty(data.TransactionId))
				{
					var onlinePayment = new OnlinePayment
					{
						ExternalId = onlineOrder.OnlinePayment.Value,
						TransactionId = data.TransactionId,
						PaymentSource = onlineOrder.OnlinePaymentSource,
						Date = DateTime.Now
					};

					await uow.SaveAsync(onlinePayment, cancellationToken: cancellationToken);
				}

				var validationResult = _onlineOrderValidatorCreator
					.Create(onlineOrder)
					.Validate(uow, true);

				if(validationResult.IsFailure)
				{
					_logger.LogInformation(
						"Не прошли валидацию онлайн заказа {OnlineOrderId} после его изменения перед оформлением заказа. На ручное...",
						onlineOrder.Id);
					
					await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
					return Result.Success();
				}
				
				_logger.LogInformation("Проводим заказ после изменения онлайн заказа {OnlineOrderId}", onlineOrder.Id);
				await _orderService.TryCreateOrderFromOnlineOrderAndAcceptAsync(
					uow,
					onlineOrder,
					_routeListService,
					cancellationToken
				);
			}			

			await TryBindRecurrentPaymentAsync(uow, onlineOrder, data, cancellationToken);

			await TryChargeRecurrentPaymentAsync(uow, onlineOrder, cancellationToken);

			await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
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

		private Result ValidateRecurrentPayment(
			OnlineOrder onlineOrder,
			TemplateRecurrentPaymentData recurrentPayment
			)
		{
			var onlineOrderV2 = onlineOrder.As<OnlineOrderV2>();

			if(onlineOrderV2 is null
				|| !onlineOrderV2.IsAutoOrderEnabled
				|| onlineOrderV2.Template is null
			)
			{
				return Result.Success();
			}
			
			if(recurrentPayment is null)
			{
				return Result.Failure(OnlineOrderErrors.RecurrentPayment.IsEmptyRecurrentPayment);
			}

			if(string.IsNullOrWhiteSpace(recurrentPayment.Token))
			{
				return Result.Failure(OnlineOrderErrors.RecurrentPayment.IsEmptyToken);
			}
			
			if(string.IsNullOrWhiteSpace(recurrentPayment.AccountId))
			{
				return Result.Failure(OnlineOrderErrors.RecurrentPayment.IsEmptyAccountId);
			}
			
			//уточнить по поводу последних двух параметров
			return Result.Success();
		}

		private async Task<Result> TryUpdateUnPaidOnlineOrderWithOrders(
			IUnitOfWork uow,
			IEnumerable<Order> orders,
			OnlineOrder onlineOrder,
			UpdateOnlineOrderFromChangeRequest data,
			DeliverySchedule deliverySchedule,
			CancellationToken cancellationToken)
		{
			var transferResult = await TryApplyDeliveryTransferAsync(uow, onlineOrder, deliverySchedule, data, cancellationToken);
			if(transferResult.IsFailure || transferResult.Value)
			{
				return transferResult;
			}

			var needUpdate = true;

			foreach(var order in orders)
			{
				if(OrderEntity.GetOnClosingOrderStatuses.Contains(order.OrderStatus)
					&& (order.PaymentType is PaymentType.Cash
						|| order.PaymentType is PaymentType.DriverApplicationQR
						|| order.PaymentType is PaymentType.SmsQR
						|| order.PaymentType is PaymentType.PaidOnline
						|| order.PaymentType is PaymentType.Terminal)
					&& !order.OnlinePaymentNumber.HasValue)
				{
					needUpdate &= true;
				}
				else
				{
					needUpdate = false;
				}
			}

			if(!needUpdate)
			{
				_logger.LogWarning(
					"Пришел запрос на изменение неоплаченного онлайна {OnlineOrderId} с уже выставленным заказом(ми), бракуем",
					onlineOrder.Id);

				return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOrderAlreadyProcessingAndCannotChanged);
			}

			onlineOrder.UpdateOnlineOrderPaymentData(
				uow,
				data.OnlineOrderPaymentType,
				data.OnlinePaymentSource,
				data.PaymentStatus,
				data.UnPaidReason,
				data.OnlinePayment,
				data.RecurrentPayment
				);

			if(data.OnlinePayment.HasValue
				&& data.PaymentStatus is OnlineOrderPaymentStatus.Paid
				&& data.OnlineOrderPaymentType.HasValue)
			{
				_onlinePaymentAcceptanceHandler.AcceptOnlinePayment(
					uow,
					orders,
					data.OnlinePayment.Value,
					data.OnlineOrderPaymentType.Value.ToOrderPaymentType(),
					uow.GetById<PaymentFrom>(data.OnlinePaymentSource.ConvertToPaymentFromId(_orderSettings)));
			}

			await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
			return Result.Success();
		}

		private async Task<Result> TryUpdatePaidOnlineOrder(
			IUnitOfWork uow,
			IEnumerable<Order> orders,
			OnlineOrder onlineOrder,
			DeliverySchedule deliverySchedule,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken)
		{
			_logger.LogWarning("Пришел запрос на изменение оплаченного онлайна {OnlineOrderId}", onlineOrder.Id);

			if(!orders.Any())
			{
				_logger.LogInformation("Оплаченный онлайн {OnlineOrderId} без выставленных заказов", onlineOrder.Id);

				if(onlineOrder.EmployeeWorkWith != null)
				{
					return Result.Failure(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOrderAlreadyProcessingAndCannotChanged);
				}

				onlineOrder.UpdateOnlineOrderDeliveryData(
					deliverySchedule,
					data.DeliveryScheduleId,
					data.DeliveryDate,
					data.IsFastDelivery);

				await SaveOnlineOrder(uow, onlineOrder, cancellationToken);

				return Result.Success();
			}

			var transferResult = await TryApplyDeliveryTransferAsync(uow, onlineOrder, deliverySchedule, data, cancellationToken);
			if(transferResult.IsFailure || transferResult.Value)
			{
				return transferResult;
			}
			else
			{
				_logger.LogInformation(
					"Параметры доставки не изменились для оплаченного онлайна {OnlineOrderId}, обновляем метаданные",
					onlineOrder.Id);

				onlineOrder.UpdateOnlineOrderDeliveryData(
					deliverySchedule,
					data.DeliveryScheduleId,
					data.DeliveryDate,
					data.IsFastDelivery);

				await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
			}
			await uow.CommitAsync(cancellationToken);
			return Result.Success();
		}

		private Order GetActiveOrder(OnlineOrder onlineOrder)
		{
			var undeliveryStatuses = _orderRepository.GetUndeliveryStatuses();
			return onlineOrder.Orders.FirstOrDefault(x => !undeliveryStatuses.Contains(x.OrderStatus));
		}

		private async Task<Result<bool>> TryApplyDeliveryTransferAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			DeliverySchedule deliverySchedule,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken)
		{
			var activeOrder = GetActiveOrder(onlineOrder);
			if(activeOrder is null)
			{
				return Result.Failure<bool>(Vodovoz.Errors.Orders.OnlineOrderErrors.IsOnlineOrderDoesNotHaveALinkedOrder);
			}

			var deliveryParametersChanged = _orderTransferLogicService.IsDeliveryParametersChanged(
				activeOrder,
				data.DeliveryDate,
				data.DeliveryScheduleId);

			if(!deliveryParametersChanged)
			{
				return Result.Success(false);
			}

			_logger.LogInformation(
				"Параметры доставки оплаченного онлайна {OnlineOrderId} изменились, применяем перенос",
				onlineOrder.Id);

			var transferResult = await _orderTransferLogicService.ApplyTransferAsync(
				uow,
				activeOrder,
				onlineOrder,
				data.DeliveryDate,
				deliverySchedule,
				data.Source,
				cancellationToken);

			await uow.CommitAsync(cancellationToken);

			if(transferResult.IsFailure)
			{
				var errorMessage = transferResult.Errors.FirstOrDefault()?.Message ?? "Неизвестная ошибка";
				_logger.LogError(
					"Ошибка при переносе заказа {OrderId} оплаченного онлайна {OnlineOrderId}: {ErrorMessage}",
					activeOrder.Id,
					onlineOrder.Id,
					errorMessage);

				return Result.Failure<bool>(Vodovoz.Errors.Orders.OnlineOrderErrors.CantUpdateOrder(errorMessage));
			}

			return Result.Success(true);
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
					if(onlineOrder.Template.Status == OnlineOrderTemplateStatus.AwaitingPayment)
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
				if(onlineOrder.OnlineOrderPaymentStatus != OnlineOrderPaymentStatus.Paid)
				{
					onlineOrder.ClearPaymentData();
				}

				if(onlineOrder.Template != null)
				{
					var template = onlineOrder.Template;
					if(template.Status == OnlineOrderTemplateStatus.AwaitingPayment
						&& template.HasPaymentProblem())
					{
						template.Status = OnlineOrderTemplateStatus.PaymentProblem;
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
		
		private async Task SaveOnlineOrder(IUnitOfWork uow, OnlineOrder onlineOrder, CancellationToken cancellationToken)
		{
			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}

		/// <summary>
		/// Привязка токена рекуррентного платежа к шаблону автозаказа.
		/// Вызывается после успешного обновления заказа, перед сохранением.
		/// Провал привязки не отменяет обработку заказа - только логирование.
		/// </summary>
		private async Task TryBindRecurrentPaymentAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken)
		{
			if(data.RecurrentPayment is null
				|| onlineOrder.Template is null)
			{
				return;
			}

			try
			{
				await _recurrentPaymentBindingService.TryBindAsync(uow, onlineOrder, data.RecurrentPayment, cancellationToken);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка привязки рекуррентного платежа для заказа {OnlineOrderId}", onlineOrder.Id);
			}
		}

		/// <summary>
		/// Рекуррентное списание средств по сохранённому токену для автозаказа.
		/// Вызывается после привязки рекуррентного платежа, перед сохранением заказа.
		/// Провал списания не отменяет обработку заказа - только логирование.
		/// </summary>
		private async Task TryChargeRecurrentPaymentAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken)
		{
			if(onlineOrder.Template is null)
			{
				return;
			}

			if(onlineOrder.OnlineOrderPaymentStatus is OnlineOrderPaymentStatus.Paid)
			{
				return;
			}

			var chargeResult = await _recurrentPaymentChargeService.TryChargeAsync(uow, onlineOrder, cancellationToken);

			switch(chargeResult.Outcome)
			{
				case RecurrentPaymentChargeOutcome.Charged:
					onlineOrder.UpdateOnlineOrderPaymentData(
						uow,
						OnlineOrderPaymentType.PaidOnline,
						onlineOrder.OnlinePaymentSource,
						OnlineOrderPaymentStatus.Paid,
						null,
						onlineOrder.OnlinePayment,
						null);

					await SaveOnlineOrder(uow, onlineOrder, cancellationToken);

					_logger.LogInformation(
						"Рекуррентное списание проведено: заказ {OnlineOrderId}, транзакция {TransactionId}",
						onlineOrder.Id,
						chargeResult.TransactionId);

					break;
				case RecurrentPaymentChargeOutcome.Declined:
					// TODO-6115 куда писать клиентские инциденты списаний (открытый вопрос №13)
					_logger.LogWarning(
						"Рекуррентное списание отклонено: заказ {OnlineOrderId}, reasonCode {ReasonCode}",
						onlineOrder.Id,
						chargeResult.ReasonCode);

					break;
				case RecurrentPaymentChargeOutcome.ThreeDsRequired:
					// TODO-6115 обработка 3-D Secure при рекуррентном списании (открытый вопрос №8)
					_logger.LogWarning(
						"Рекуррентное списание требует 3-D Secure: заказ {OnlineOrderId}",
						onlineOrder.Id);

					break;
				case RecurrentPaymentChargeOutcome.TechnicalError:
					_logger.LogError(
						"Техническая ошибка рекуррентного списания: заказ {OnlineOrderId}, {Message}",
						onlineOrder.Id,
						chargeResult.Message);

					break;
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

		private async Task<bool> TryNotifyCustomerAboutOrderPaidAsync(
			IUnitOfWork uow,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken
			)
		{
			var needCustomerOrderPaidNotification =
				data.PaymentStatus == OnlineOrderPaymentStatus.Paid
				&& data.OnlinePayment != null
				&& data.OnlineOrderPaymentType != null
				&& data.OnlineOrderId != null;

			if(needCustomerOrderPaidNotification)
			{
				var customerOrderPaidEvent = new CustomerNotificationDomainEvent(
					CustomerNotificationEventType.OrderPaid,
					data.Source,
					data.OnlineOrderId.Value
					);
				
				return await _outboxNotificationPublisher.TryPublishAsync(uow, customerOrderPaidEvent, cancellationToken);
			}

			return false;
		}
	}
}
