using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CustomerNotifications.Contracts;
using CustomerOrdersApi.Library.Config;
using CustomerOrdersApi.Library.V8.Dto.Orders;
using CustomerOrdersApi.Library.V8.Dto.Orders.RequestsForCall;
using CustomerOrdersApi.Library.V8.Extensions;
using CustomerOrdersApi.Library.V8.Factories;
using CustomerOrdersApi.Library.V8.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using Vodovoz.Core.Application.Orders.Services;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Logistic;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.Errors.Orders;
using Vodovoz.Extensions;
using Vodovoz.Services.Logistics;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Factories;
using VodovozBusiness.Services.Orders;
using VodovozBusiness.Services.Payments.PaymentsByToken;
using VodovozInfrastructure.Cryptography;

namespace CustomerOrdersApi.Library.V8.Services
{
	public class CustomerOrdersService : ICustomerOrdersService
	{
		private readonly ILogger<CustomerOrdersService> _logger;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly ISignatureManager _signatureManager;
		private readonly ICustomerOrderFactory _customerOrderFactory;
		private readonly IOrderSettings _orderSettings;
		private readonly IOrderService _orderService;
		private readonly IRouteListService _routeListService;
		private readonly IOrderRepository _orderRepository;
		private readonly ICustomerOrderRepository _customerOrderRepository;
		private readonly IOnlineOrderRepository _onlineOrderRepository;
		private readonly IRouteListRepository _routeListRepository;
		private readonly IGenericRepository<OrderRating> _genericRatingRepository;
		private readonly IUnPaidOnlineOrderHandler _unPaidOnlineOrderHandler;
		private readonly ICourierTrackingService _courierTrackingService;
		private readonly IOptionsMonitor<CourierCoordinatesOptions> _courierCoordinatesOptions;
		private readonly IConfigurationSection _signaturesSection;
		private readonly IOrderOnlinePaymentAcceptanceHandler _onlinePaymentAcceptanceHandler;
		private readonly ICustomerOrderTransferService _orderTransferLogicService;
		private readonly IPaymentByTokenBindingService _paymentByTokenBindingService;
		private readonly IOnlineOrderValidatorCreator _onlineOrderValidatorCreator;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _outboxNotificationPublisher;

		public CustomerOrdersService(
			ILogger<CustomerOrdersService> logger,
			IUnitOfWorkFactory unitOfWorkFactory,
			ISignatureManager signatureManager,
			ICustomerOrderFactory customerOrderFactory,
			IOrderSettings orderSettings,
			IOrderService orderService,
			IRouteListService routeListService,
			IOrderRepository orderRepository,
			ICustomerOrderRepository customerOrderRepository,
			IOnlineOrderRepository onlineOrderRepository,
			IRouteListRepository routeListRepository,
			IGenericRepository<OrderRating> genericRatingRepository,
			IUnPaidOnlineOrderHandler unPaidOnlineOrderHandler,
			ICourierTrackingService courierTrackingService,
			IConfiguration configuration,
			IOptionsMonitor<CourierCoordinatesOptions> courierCoordinatesOptions,
			IOrderOnlinePaymentAcceptanceHandler onlinePaymentAcceptanceHandler,
			ICustomerOrderTransferService orderTransferLogicService,
			IPaymentByTokenBindingService paymentByTokenBindingService,
			IOnlineOrderValidatorCreator onlineOrderValidatorCreator,
			IOutboxNotificationPublisher<CustomerNotificationDomainEvent> outboxNotificationPublisher
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_signatureManager = signatureManager ?? throw new ArgumentNullException(nameof(signatureManager));
			_customerOrderFactory = customerOrderFactory ?? throw new ArgumentNullException(nameof(customerOrderFactory));
			_orderSettings = orderSettings ?? throw new ArgumentNullException(nameof(orderSettings));
			_orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
			_routeListService = routeListService ?? throw new ArgumentNullException(nameof(routeListService));
			_orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
			_customerOrderRepository = customerOrderRepository ?? throw new ArgumentNullException(nameof(customerOrderRepository));
			_onlineOrderRepository = onlineOrderRepository ?? throw new ArgumentNullException(nameof(onlineOrderRepository));
			_routeListRepository = routeListRepository ?? throw new ArgumentNullException(nameof(routeListRepository));
			_genericRatingRepository = genericRatingRepository ?? throw new ArgumentNullException(nameof(genericRatingRepository));
			_unPaidOnlineOrderHandler = unPaidOnlineOrderHandler ?? throw new ArgumentNullException(nameof(unPaidOnlineOrderHandler));
			_courierTrackingService = courierTrackingService ?? throw new ArgumentNullException(nameof(courierTrackingService));
			_courierCoordinatesOptions = courierCoordinatesOptions ?? throw new ArgumentNullException(nameof(courierCoordinatesOptions));
			_onlinePaymentAcceptanceHandler =
				onlinePaymentAcceptanceHandler ?? throw new ArgumentNullException(nameof(onlinePaymentAcceptanceHandler));
			_orderTransferLogicService = orderTransferLogicService ?? throw new ArgumentNullException(nameof(orderTransferLogicService));
			_paymentByTokenBindingService = paymentByTokenBindingService ?? throw new ArgumentNullException(nameof(paymentByTokenBindingService));
			_onlineOrderValidatorCreator = onlineOrderValidatorCreator ?? throw new ArgumentNullException(nameof(onlineOrderValidatorCreator));
			_outboxNotificationPublisher = outboxNotificationPublisher ?? throw new ArgumentNullException(nameof(outboxNotificationPublisher));

			_signaturesSection = configuration.GetSection("Signatures");
		}

		#region ValidateSignature

		public bool ValidateOrderSignature(ICreatingOnlineOrder creatingOnlineOrder, out string generatedSignature)
		{
			var sourceSign = GetSourceSign(creatingOnlineOrder.Source);

			return _signatureManager.Validate(
				creatingOnlineOrder.Signature,
				new OrderSignatureParams
				{
					OrderId = creatingOnlineOrder.ExternalOrderId.ToString(),
					OrderSumInKopecks = (int)(creatingOnlineOrder.OrderSum * 100),
					ShopId = (int)creatingOnlineOrder.Source,
					Sign = sourceSign
				},
				out generatedSignature);
		}

		public bool ValidateOrderRatingSignature(OrderRatingInfoForCreateDto orderRatingInfo, out string generatedSignature)
		{
			var sourceSign = GetSourceSign(orderRatingInfo.Source);

			return _signatureManager.Validate(
				orderRatingInfo.Signature,
				new OrderRatingSignatureParams
				{
					OrderNumber = orderRatingInfo.OrderId.HasValue
						? orderRatingInfo.OrderId.ToString()
						: orderRatingInfo.OnlineOrderId.ToString(),
					Rating = orderRatingInfo.Rating,
					ShopId = (int)orderRatingInfo.Source,
					Sign = sourceSign
				},
				out generatedSignature);
		}

		public bool ValidateOrderInfoSignature(GetDetailedOrderInfoDto getDetailedOrderInfoDto, out string generatedSignature)
		{
			var sourceSign = GetSourceSign(getDetailedOrderInfoDto.Source);

			return _signatureManager.Validate(
				getDetailedOrderInfoDto.Signature,
				new OrderInfoSignatureParams
				{
					OrderId = getDetailedOrderInfoDto.OrderId.HasValue
						? getDetailedOrderInfoDto.OrderId.ToString()
						: getDetailedOrderInfoDto.OnlineOrderId.ToString(),
					ShopId = (int)getDetailedOrderInfoDto.Source,
					Sign = sourceSign
				},
				out generatedSignature);
		}

		public bool ValidateCounterpartyOrdersSignature(GetOrdersDto getOrdersDto, out string generatedSignature)
		{
			var sourceSign = GetSourceSign(getOrdersDto.Source);

			return _signatureManager.Validate(
				getOrdersDto.Signature,
				new CounterpartyOrdersSignatureParams
				{
					CounterpartyId = getOrdersDto.CounterpartyErpId.ToString(),
					Page = getOrdersDto.Page,
					ShopId = (int)getOrdersDto.Source,
					Sign = sourceSign
				},
				out generatedSignature);
		}

		public bool ValidateOnlineOrderPaymentStatusUpdatedSignature(
			OnlineOrderPaymentStatusUpdatedDto paymentStatusUpdatedDto, out string generatedSignature)
		{
			var sourceSign = GetSourceSign(paymentStatusUpdatedDto.Source);

			return _signatureManager.Validate(
				paymentStatusUpdatedDto.Signature,
				new OnlineOrderPaymentStatusUpdatedSignatureParams
				{
					OnlineOrderId = paymentStatusUpdatedDto.ExternalOrderId.ToString(),
					OnlinePayment = paymentStatusUpdatedDto.OnlinePayment,
					ShopId = (int)paymentStatusUpdatedDto.Source,
					Sign = sourceSign
				},
				out generatedSignature);
		}

		public bool ValidateRequestForCallSignature(CreatingRequestForCallDto creatingInfoDto, out string generatedSignature)
		{
			var sourceSign = GetSourceSign(creatingInfoDto.Source);

			return _signatureManager.Validate(
				creatingInfoDto.Signature,
				new RequestForCallSignatureParams
				{
					PhoneNumber = creatingInfoDto.PhoneNumber,
					ShopId = (int)creatingInfoDto.Source,
					Sign = sourceSign
				},
				out generatedSignature);
		}

		#endregion

		public async Task<DetailedOrderInfoDto> GetDetailedOrderInfo(
			GetDetailedOrderInfoDto getDetailedOrderInfoDto,
			CancellationToken cancellationToken
			)
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot();

			var ratingAvailableFrom = _orderSettings.GetDateAvailabilityRatingOrder;
			OrderRating orderRating = null;
			OnlineOrder onlineOrder = null;

			var timers = uow.GetAll<OnlineOrderTimers>().FirstOrDefault();

			if(getDetailedOrderInfoDto.OnlineOrderId.HasValue)
			{
				onlineOrder = uow.GetById<OnlineOrder>(getDetailedOrderInfoDto.OnlineOrderId.Value);
			}

			if(getDetailedOrderInfoDto.OrderId.HasValue)
			{
				var order = uow.GetById<Order>(getDetailedOrderInfoDto.OrderId.Value);

				orderRating = _genericRatingRepository.Get(
						uow,
						x => x.Order.Id == order.Id)
					.FirstOrDefault();

				var driverPositionData = await _courierTrackingService.GetDriverPositionData(uow, order, cancellationToken);
				var isOrderWasSelectedAsNext =
					driverPositionData.EstablishedRoute || await _routeListRepository.IsOrderEverWasSelectedAsNext(uow, order.Id, cancellationToken);

				var driversMangoExtensionNumber =
					await _orderRepository.GetDriversMangoExtensionNumberByOrderId(uow, order.Id, cancellationToken);

				return await _customerOrderFactory.CreateDetailedOrderInfo(
					uow,
					getDetailedOrderInfoDto.Source,
					order,
					orderRating,
					timers,
					onlineOrder,
					ratingAvailableFrom,
					driversMangoExtensionNumber,
					driverPositionData.EstablishedRoute,
					isOrderWasSelectedAsNext,
					driverPositionData.CoordinatesLastUpdateTime,
					cancellationToken
					);
			}

			orderRating = _genericRatingRepository.Get(
					uow,
					x => x.OnlineOrder.Id == onlineOrder.Id)
				.FirstOrDefault();

			return await _customerOrderFactory.CreateDetailedOrderInfo(
				uow,
				onlineOrder,
				orderRating,
				timers,
				getDetailedOrderInfoDto.OrderId,
				ratingAvailableFrom,
				cancellationToken
			);
		}

		public async Task<OrdersDto> GetOrders(GetOrdersDto getOrdersDto, CancellationToken cancellationToken)
		{
			var skipElements = (getOrdersDto.Page - 1) * getOrdersDto.OrdersCountOnPage;
			var dateAvailabilityRating = _orderSettings.GetDateAvailabilityRatingOrder;

			using var uow = _unitOfWorkFactory.CreateWithoutRoot();
			var allOrders = GetAllCounterpartyOrders(uow, getOrdersDto, dateAvailabilityRating);

			var orderDtos = allOrders
				.OrderByDescending(x => x.DeliveryDate)
				.ThenByDescending(x => x.CreatedDateTimeUtc)
				.Skip(skipElements)
				.Take(getOrdersDto.OrdersCountOnPage)
				.ToArray();

			foreach(var orderDto in orderDtos)
			{
				var driverPositionData = await _courierTrackingService.GetDriverPositionData(uow, orderDto, cancellationToken);
				orderDto.UpdateTrackingAvailability(
					driverPositionData.EstablishedRoute,
					driverPositionData.CoordinatesLastUpdateTime,
					_courierCoordinatesOptions.CurrentValue.TrackingLostTimeout);
			}

			return new OrdersDto
			{
				Orders = orderDtos,
				OrdersCount = allOrders.Length
			};
		}

		public async Task<ActiveOrdersDto> GetCurrentClientOrders(
			GetCounterpartyOrdersDto getCounterpartyOrdersDto,
			CancellationToken cancellationToken = default)
		{
			var skipElements = (getCounterpartyOrdersDto.Page - 1) * getCounterpartyOrdersDto.OrdersCountOnPage;
			var dateAvailabilityRating = _orderSettings.GetDateAvailabilityRatingOrder;

			using var uow = _unitOfWorkFactory.CreateWithoutRoot("Сервис онлайн заказов.Получение текущих активных заказов клиента");

			var activeStatuses = new[]
			{
				ExternalOrderStatus.OrderPerformed,
				ExternalOrderStatus.OrderDelivering
			};

			var activeOrders =
				GetAllCounterpartyOrders(uow, getCounterpartyOrdersDto, dateAvailabilityRating, activeStatuses)
				.OrderByDescending(x => x.DeliveryDate)
				.ThenByDescending(x => x.CreatedDateTimeUtc)
				.Skip(skipElements)
				.Take(getCounterpartyOrdersDto.OrdersCountOnPage)
				.ToArray();

			var activeOrderDtos = new List<ActiveOrderDto>();

			foreach(var orderDto in activeOrders)
			{
				bool establishedRoute = false;
				DateTime? driversCoordinatesLastUpdateTime = null;
				bool isOrderWasSelectedAsNext = false;

				if(orderDto.OrderId.HasValue)
				{
					var order = uow.GetById<Order>(orderDto.OrderId.Value);

					if(order != null)
					{
						var driverPositionData = await _courierTrackingService.GetDriverPositionData(uow, order, cancellationToken);
						establishedRoute = driverPositionData.EstablishedRoute;
						driversCoordinatesLastUpdateTime = driverPositionData.CoordinatesLastUpdateTime;
						isOrderWasSelectedAsNext =
							establishedRoute || await _routeListRepository.IsOrderEverWasSelectedAsNext(uow, order.Id, cancellationToken);
					}
				}

				var activeOrderDto =
					_customerOrderFactory.CreateActiveOrderInfo(
						orderDto,
						establishedRoute,
						isOrderWasSelectedAsNext,
						driversCoordinatesLastUpdateTime);

				activeOrderDtos.Add(activeOrderDto);
			}

			return new ActiveOrdersDto
			{
				Orders = activeOrderDtos.ToArray(),
				OrdersCount = activeOrders.Length
			};
		}

		private OrderDto[] GetAllCounterpartyOrders(
			IUnitOfWork uow,
			GetCounterpartyOrdersDto getCounterpartyOrdersDto,
			DateTime dateAvailabilityRating,
			IEnumerable<ExternalOrderStatus> orderStatuses = null)
		{
			var ordersWithoutOnlineOrders =
				_customerOrderRepository.GetCounterpartyOrdersWithoutOnlineOrders(
					uow, getCounterpartyOrdersDto.CounterpartyErpId, dateAvailabilityRating, orderStatuses);
			var onlineOrdersWithOrders =
				GetOnlineOrdersWithOrdersInfo(getCounterpartyOrdersDto, uow, dateAvailabilityRating, orderStatuses);
			var onlineOrdersWithoutOrders =
				_customerOrderRepository.GetCounterpartyOnlineOrdersWithoutOrder(
					uow, getCounterpartyOrdersDto.CounterpartyErpId, dateAvailabilityRating, orderStatuses);

			return ordersWithoutOnlineOrders
				.Concat(onlineOrdersWithOrders)
				.Concat(onlineOrdersWithoutOrders)
				.ToArray();
		}

		private IEnumerable<OrderDto> GetOnlineOrdersWithOrdersInfo(
			GetCounterpartyOrdersDto getCounterpartyOrdersDto,
			IUnitOfWork uow,
			DateTime dateAvailabilityRating,
			IEnumerable<ExternalOrderStatus> orderStatuses = null)
		{
			var onlineOrdersInfo = new List<OrderDto>();
			var ordersFromOnlineOrders =
				_customerOrderRepository.GetCounterpartyOrdersFromOnlineOrders(
						uow, getCounterpartyOrdersDto.CounterpartyErpId, dateAvailabilityRating, orderStatuses)
					.ToLookup(x => x.OnlineOrderId);

			foreach(var ordersFromOnlineOrdersGroup in ordersFromOnlineOrders)
			{
				OrderDto onlineOrderInfo;
				if(ordersFromOnlineOrdersGroup.Count() == 1)
				{
					var orderDto = ordersFromOnlineOrdersGroup.First();
					onlineOrderInfo = new OrderDto
					{
						OrderId = orderDto.OrderId,
						OnlineOrderId = orderDto.OnlineOrderId,
						DeliveryDate = orderDto.DeliveryDate,
						CreatedDateTimeUtc = orderDto.CreatedDateTimeUtc,
						DeliveryAddress = orderDto.DeliveryAddress,
						DeliverySchedule = orderDto.DeliverySchedule,
						RatingValue = orderDto.RatingValue,
						IsRatingAvailable = orderDto.IsRatingAvailable,
						IsNeedPay = false,
						DeliveryPointId = orderDto.DeliveryPointId,
						OrderSum = orderDto.OrderSum,
						OrderStatus = orderDto.OrderStatus
					};

					onlineOrdersInfo.Add(onlineOrderInfo);
				}
				else
				{
					foreach(var orderDto in ordersFromOnlineOrdersGroup)
					{
						onlineOrderInfo = new OrderDto
						{
							OrderId = orderDto.OrderId,
							DeliveryDate = orderDto.DeliveryDate,
							CreatedDateTimeUtc = orderDto.CreatedDateTimeUtc,
							DeliveryAddress = orderDto.DeliveryAddress,
							DeliverySchedule = orderDto.DeliverySchedule,
							RatingValue = orderDto.RatingValue,
							IsRatingAvailable = orderDto.IsRatingAvailable,
							IsNeedPay = false,
							DeliveryPointId = orderDto.DeliveryPointId,
							OrderSum = orderDto.OrderSum,
							OrderStatus = orderDto.OrderStatus
						};
						onlineOrdersInfo.Add(onlineOrderInfo);
					}
				}
			}

			return onlineOrdersInfo;
		}

		public IEnumerable<OrderRatingReasonDto> GetOrderRatingReasons()
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot();
			var reasons = uow.GetAll<OrderRatingReason>().ToArray();

			return _customerOrderFactory.GetOrderRatingReasonDtos(reasons);
		}

		public void CreateOrderRating(OrderRatingInfoForCreateDto orderRatingInfo)
		{
			var negativeRating = _orderSettings.GetOrderRatingForMandatoryProcessing;
			var orderRating = OrderRating.Create(
				orderRatingInfo.Source,
				orderRatingInfo.Rating,
				orderRatingInfo.Comment,
				orderRatingInfo.OnlineOrderId,
				orderRatingInfo.OrderId,
				orderRatingInfo.OrderRatingReasonsIds,
				negativeRating);

			using var uow = _unitOfWorkFactory.CreateWithoutRoot();
			uow.Save(orderRating);
			uow.Commit();
		}

		public bool TryUpdateOnlineOrderPaymentStatus(OnlineOrderPaymentStatusUpdatedDto paymentStatusUpdatedDto)
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot();
			var onlineOrder = _onlineOrderRepository.GetOnlineOrderByExternalId(uow, paymentStatusUpdatedDto.ExternalOrderId);

			if(onlineOrder is null)
			{
				return false;
			}

			onlineOrder.OnlinePayment = paymentStatusUpdatedDto.OnlinePayment;
			onlineOrder.OnlinePaymentSource = paymentStatusUpdatedDto.OnlinePaymentSource;
			onlineOrder.OnlineOrderPaymentStatus = paymentStatusUpdatedDto.OnlineOrderPaymentStatus;
			uow.Save(onlineOrder);
			uow.Commit();
			return true;
		}

		public void CreateRequestForCall(CreatingRequestForCallDto creatingInfoDto)
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot();

			Nomenclature nomenclature = null;
			Counterparty counterparty = null;

			if(creatingInfoDto.NomenclatureErpId.HasValue)
			{
				nomenclature = uow.GetById<Nomenclature>(creatingInfoDto.NomenclatureErpId.Value);
			}

			if(creatingInfoDto.CounterpartyErpId.HasValue)
			{
				counterparty = uow.GetById<Counterparty>(creatingInfoDto.CounterpartyErpId.Value);
			}

			var requestForCall = creatingInfoDto.ToRequestForCall(nomenclature, counterparty);

			uow.Save(requestForCall);
			uow.Commit();
		}

		public (int HttpCode, string Message, AvailablePaymentMethods AvailablePayments) GetAvailablePaymentMethods(
			GetAvailablePaymentMethodsDto getAvailablePaymentMethods)
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot("Сервис онлайн заказов. Получение доступных способов оплат");
			var onlineOrder = _onlineOrderRepository.GetOnlineOrderById(uow, getAvailablePaymentMethods.OnlineOrderId);

			var result = _unPaidOnlineOrderHandler.CanChangePaymentType(uow, onlineOrder);

			if(result.IsFailure)
			{
				var firstError = result.Errors.First();
				return (int.Parse(firstError.Code), firstError.Message, null);
			}

			var availablePayments = AvailablePaymentMethods.Create(getAvailablePaymentMethods.Source, onlineOrder.OnlineOrderPaymentType);

			return (200, null, availablePayments);
		}

		public async Task<Result<ChangedOrderDto>> UpdateOrderAsync(ChangingOrderDto changingOrderDto, CancellationToken cancellationToken)
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot("Сервис онлайн заказов. Изменение заказа");

			var orders = _orderRepository.GetOrdersFromOnlineOrder(uow, changingOrderDto.OnlineOrderId ?? 0);
			var onlineOrder = uow.GetAll<OnlineOrder>().FirstOrDefault(x => x.Id == changingOrderDto.OnlineOrderId);
			var deliverySchedule = uow.GetAll<Vodovoz.Domain.Logistic.DeliverySchedule>()
				.FirstOrDefault(x => x.Id == changingOrderDto.DeliveryScheduleId);

			var result = await TryUpdateOrderAsync(
				uow,
				orders,
				onlineOrder,
				deliverySchedule,
				changingOrderDto.ToUpdateOnlineOrderFromChangeRequest(),
				cancellationToken);

			if(result.IsFailure)
			{
				return Result.Failure<ChangedOrderDto>(result.Errors);
			}

			var changedOrderDto = ChangedOrderDto.Create(changingOrderDto.OnlineOrderId);

			return Result.Success(changedOrderDto);
		}
		
		private async Task<Result> TryUpdateOrderAsync(
			IUnitOfWork uow,
			IEnumerable<Order> orders,
			OnlineOrder onlineOrder,
			DeliverySchedule deliverySchedule,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken)
		{
			if(onlineOrder is null)
			{
				return Result.Failure(OnlineOrderErrors.OnlineOrderNotFound());
			}
			
			var paymentByTokenValidationResult = ValidatePaymentByToken(onlineOrder, data.PaymentByToken);

			if(paymentByTokenValidationResult.IsFailure)
			{
				return Result.Failure(paymentByTokenValidationResult.Errors);
			}
			
			if(data.PaymentStatus is OnlineOrderPaymentStatus.Paid && !data.OnlinePayment.HasValue)
			{
				return Result.Failure(OnlineOrderErrors.OnlineOrderIsPaidButOnlinePaymentIsEmpty);
			}
			
			if(data.DeliveryScheduleId.HasValue && deliverySchedule is null)
			{
				return Result.Failure(OnlineOrderErrors.IsUnknownDeliverySchedule);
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
					onlineOrder.UpdateOnlineOrderPaymentData(
						uow,
						data.OnlineOrderPaymentType,
						data.OnlinePaymentSource,
						data.PaymentStatus,
						data.UnPaidReason,
						data.OnlinePayment
						);
					
					await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
					return Result.Success();
				}
				
				if(onlineOrder.EmployeeWorkWith != null
					&& onlineOrder.Template is null)
				{
					return Result.Failure(OnlineOrderErrors.IsOrderAlreadyProcessingAndCannotChanged);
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

			await TryBindPaymentByTokenAsync(uow, onlineOrder, data, cancellationToken);

			await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
			return Result.Success();
		}
		
		private Result ValidatePaymentByToken(
			OnlineOrder onlineOrder,
			TemplatePaymentByTokenData paymentByToken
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
			
			if(paymentByToken is null)
			{
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyPaymentByToken);
			}

			if(string.IsNullOrWhiteSpace(paymentByToken.Token))
			{
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyToken);
			}
			
			if(string.IsNullOrWhiteSpace(paymentByToken.AccountId))
			{
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyAccountId);
			}
			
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
					return Result.Failure(OnlineOrderErrors.IsOrderAlreadyProcessingAndCannotChanged);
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

				return Result.Failure(OnlineOrderErrors.IsOrderAlreadyProcessingAndCannotChanged);
			}

			onlineOrder.UpdateOnlineOrderPaymentData(
				uow,
				data.OnlineOrderPaymentType,
				data.OnlinePaymentSource,
				data.PaymentStatus,
				data.UnPaidReason,
				data.OnlinePayment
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

			await TryBindPaymentByTokenAsync(uow, onlineOrder, data, cancellationToken);

			await SaveOnlineOrder(uow, onlineOrder, cancellationToken);
			return Result.Success();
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
				return Result.Failure<bool>(OnlineOrderErrors.IsOnlineOrderDoesNotHaveALinkedOrder);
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

				return Result.Failure<bool>(OnlineOrderErrors.CantUpdateOrder(errorMessage));
			}

			return Result.Success(true);
		}
		
		private Order GetActiveOrder(OnlineOrder onlineOrder)
		{
			var undeliveryStatuses = _orderRepository.GetUndeliveryStatuses();
			return onlineOrder.Orders.FirstOrDefault(x => !undeliveryStatuses.Contains(x.OrderStatus));
		}
		
		/// <summary>
		/// Привязка сохранённого токена к шаблону автозаказа.
		/// Вызывается после успешного обновления заказа, перед сохранением.
		/// Провал привязки не отменяет обработку заказа - только логирование.
		/// </summary>
		private async Task TryBindPaymentByTokenAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			UpdateOnlineOrderFromChangeRequest data,
			CancellationToken cancellationToken)
		{
			if(data.PaymentByToken is null
				|| onlineOrder.Template is null)
			{
				return;
			}
			
			//TODO уточнить, нужно ли отвязывать токен, если поменяли тип оплаты на постоплату(налик, терминал). Скорее всего нет, т.к. это оплата заказа

			try
			{
				await _paymentByTokenBindingService.TryBindAsync(uow, onlineOrder, data.PaymentByToken, cancellationToken);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка привязки платежа по токену для заказа {OnlineOrderId}", onlineOrder.Id);
			}
		}
		
		private async Task SaveOnlineOrder(IUnitOfWork uow, OnlineOrder onlineOrder, CancellationToken cancellationToken)
		{
			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}

		private string GetSourceSign(Source source)
		{
			return _signaturesSection.GetValue<string>(source.ToString());
		}
	}
}
