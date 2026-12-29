using System;
using System.Collections.Generic;
using CustomerOrdersApi.Library.V8.Dto.Orders;
using Gamma.Utilities;
using Microsoft.Extensions.Logging;
using Mindbox.Library.Contracts;
using Mindbox.Library.Mapping;
using Mindbox.Library.Services;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.Settings.Delivery;
using Vodovoz.Settings.Database.Mindbox;
using Vodovoz.Settings.Nomenclature;
using Vodovoz.Settings.OnlineOrders;
using VodovozBusiness.Services.Orders;
using System.Threading.Tasks;
using System.Threading;
using System.Linq;
using CustomerOnlineOrdersRegistrar.V8.Factories;
using MySqlConnector;
using QS.Utilities.Debug;
using Vodovoz.Services.Logistics;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Factories;

namespace CustomerOnlineOrdersRegistrar.V8.Consumers
{
	public abstract class OnlineOrderConsumer
	{
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IOnlineOrderFactory _onlineOrderFactory;
		private readonly IDeliveryRulesSettings _deliveryRulesSettings;
		private readonly IOnlineOrderRepository _onlineOrderRepository;
		private readonly IOnlineOrderCancellationReasonSettings _onlineOrderCancellationReasonSettings;
		private readonly IOrderService _orderService;
		private readonly IRouteListService _routeListService;
		private readonly IOnlineOrderValidatorCreator _onlineOrderValidatorCreator;
		private readonly IMindboxAuthorizedLoyaltyOrderService _mindboxLoyaltyOrderService;
		private readonly IMindboxOnlineOrderEnqueuer _mindboxOnlineOrderEnqueuer;
		private readonly IMindboxSettings _mindboxSettings;
		private readonly INomenclatureSettings _nomenclatureSettings;

		protected ILogger<OnlineOrderConsumer> Logger { get; }
		protected string LastErrorCode { get; private set; }
		protected int LastBonusesWrittenOff { get; private set; }
		protected int? LastBonusesToEarn { get; private set; }

		protected OnlineOrderConsumer(
			ILogger<OnlineOrderConsumer> logger,
			IUnitOfWorkFactory unitOfWorkFactory,
			IOnlineOrderFactory onlineOrderFactory,
			IDeliveryRulesSettings deliveryRulesSettings,
			IOnlineOrderRepository onlineOrderRepository,
			IOnlineOrderCancellationReasonSettings onlineOrderCancellationReasonSettings,
			IOrderService orderService,
			IRouteListService routeListService,
			IOnlineOrderValidatorCreator onlineOrderValidatorCreator,
			IMindboxAuthorizedLoyaltyOrderService mindboxLoyaltyOrderService,
			IMindboxOnlineOrderEnqueuer mindboxOnlineOrderEnqueuer,
			IMindboxSettings mindboxSettings,
			INomenclatureSettings nomenclatureSettings
			)
		{
			Logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_onlineOrderFactory = onlineOrderFactory ?? throw new ArgumentNullException(nameof(onlineOrderFactory));
			_deliveryRulesSettings = deliveryRulesSettings ?? throw new ArgumentNullException(nameof(deliveryRulesSettings));
			_onlineOrderRepository = onlineOrderRepository ?? throw new ArgumentNullException(nameof(onlineOrderRepository));
			_onlineOrderCancellationReasonSettings =
				onlineOrderCancellationReasonSettings ?? throw new ArgumentNullException(nameof(onlineOrderCancellationReasonSettings));
			_orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
			_routeListService = routeListService ?? throw new ArgumentNullException(nameof(routeListService));
			_onlineOrderValidatorCreator = onlineOrderValidatorCreator ?? throw new ArgumentNullException(nameof(onlineOrderValidatorCreator));
			_mindboxLoyaltyOrderService = mindboxLoyaltyOrderService ?? throw new ArgumentNullException(nameof(mindboxLoyaltyOrderService));
			_mindboxOnlineOrderEnqueuer = mindboxOnlineOrderEnqueuer ?? throw new ArgumentNullException(nameof(mindboxOnlineOrderEnqueuer));
			_mindboxSettings = mindboxSettings ?? throw new ArgumentNullException(nameof(mindboxSettings));
			_nomenclatureSettings = nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings));
		}		

		protected virtual async Task<(int OnlineOrderId, int Code)> TryRegisterOnlineOrderAsync(ICreatingOnlineOrder message, CancellationToken cancellationToken)
		{
			using var uow = _unitOfWorkFactory.CreateWithoutRoot($"Создание онлайн заказа из ИПЗ {message.Source.GetEnumTitle()}");

			var existingOnlineOrder = _onlineOrderRepository.GetOnlineOrderByExternalId(uow, message.ExternalOrderId);
			var requestedBonuses = message.BonusesToWriteOff ?? 0;

			if(existingOnlineOrder != null)
			{
				if(_mindboxSettings.IsEnabled
					&& MindboxOnlineOrderRegistrationPolicy.CanResumeBonusRegistration(
						existingOnlineOrder,
						requestedBonuses))
				{
					Logger.LogInformation(
						"Повтор регистрации онлайн-заказа {ExternalOrderId}: возобновляем обработку заказа {OnlineOrderId}",
						message.ExternalOrderId,
						existingOnlineOrder.Id);

					return await ResumeBonusRegistrationAsync(uow, existingOnlineOrder, message, cancellationToken);
				}

				if(MindboxOnlineOrderRegistrationPolicy.CanResumeWithoutBonuses(
					existingOnlineOrder,
					requestedBonuses))
				{
					Logger.LogInformation(
						"Повтор регистрации онлайн-заказа {ExternalOrderId} без бонусов: снимаем неподтверждённые бонусы и продолжаем обработку заказа {OnlineOrderId}",
						message.ExternalOrderId,
						existingOnlineOrder.Id);

					return await ResumeWithoutBonusesAsync(uow, existingOnlineOrder, message, cancellationToken);
				}

				Logger.LogInformation(
					"Пришел дубль уже зарегистрированного заказа {ExternalOrderId}, пропускаем",
					message.ExternalOrderId);

				return (0, 409);
			}

			// Необходимо сделать асинхронным
			var onlineOrder = _onlineOrderFactory.CreateOnlineOrder(
				uow,
				message,
				_deliveryRulesSettings.FastDeliveryScheduleId
			);

			var itemsBonuses = message.OnlineOrderItems?.Sum(item => item.BonusesWrittenOff ?? 0) ?? 0;

			if(requestedBonuses < 0
				|| itemsBonuses != requestedBonuses
				|| (message.OnlineOrderItems?.Any(item => IsDeliveryItem(item.ErpId) && (item.BonusesWrittenOff ?? 0) != 0) ?? false))
			{
				LastErrorCode = "BonusesInvalid";
				return (0, 400);
			}

			var externalOrderId = message.ExternalOrderId;
			var needSpecialProcessingDuplicate = NeedSpecialProcessingDuplicate(uow, onlineOrder);

			if(needSpecialProcessingDuplicate != null)
			{
				MindboxOnlineOrderRegistrationPolicy.ResetBonuses(onlineOrder);

				if(needSpecialProcessingDuplicate == OnlineOrderDuplicateProcess.NeedCancel)
				{
					Logger.LogInformation("Пришел возможный дубль {ExternalOrderId} отменяем", externalOrderId);
					onlineOrder.OnlineOrderStatus = OnlineOrderStatus.Canceled;
					var cancellationReasonId = _onlineOrderCancellationReasonSettings.GetDuplicateOnlineOrderCancellationReasonId;
					onlineOrder.OnlineOrderCancellationReason = await uow.Session
						.GetAsync<OnlineOrderCancellationReason>(cancellationReasonId, cancellationToken);
				}
				else
				{
					Logger.LogInformation("Пришел возможный дубль {ExternalOrderId} отправляем на ручное", externalOrderId);
				}
			}

			if(needSpecialProcessingDuplicate is null && requestedBonuses > 0)
			{
				if(!CanApplyBonuses(uow, message))
				{
					LastErrorCode = "BonusesChanged";
					return (0, 409);
				}

				onlineOrder.MindboxTransactionId = Guid.NewGuid();
			}

			try
			{
				await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
				await uow.CommitAsync(cancellationToken);
			}
			catch(Exception e)
			{
				if(e.FindExceptionTypeInInner<MySqlException>() is { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
				{
					Logger.LogInformation("Пришел дубль уже зарегистрированного заказа {ExternalOrderId}, пропускаем", message.ExternalOrderId);
					return (0, 409);
				}

				return (0, 500);
			}

			if(needSpecialProcessingDuplicate != null)
			{
				return (onlineOrder.Id, 200);
			}

			if(requestedBonuses > 0)
			{
				var mindboxResult = await CreateMindboxOrderAsync(uow, onlineOrder, message, cancellationToken);

				if(!mindboxResult.IsSuccess)
				{
					return await HandleMindboxFailureAsync(uow, onlineOrder, mindboxResult, cancellationToken);
				}

				ApplyMindboxSuccess(onlineOrder, mindboxResult);

				LastBonusesWrittenOff = mindboxResult.BonusesWrittenOff;
				LastBonusesToEarn = mindboxResult.BonusesToEarn;

				await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
				await uow.CommitAsync(cancellationToken);
			}
			else if(CanApplyBonuses(uow, message))
			{
				await _mindboxOnlineOrderEnqueuer.EnqueueAsync(
					uow,
					onlineOrder,
					DateTime.UtcNow,
					cancellationToken);

				await uow.CommitAsync(cancellationToken);

				Logger.LogInformation(
					"Онлайн-заказ {OnlineOrderId} без списания бонусов поставлен в очередь Mindbox",
					onlineOrder.Id);
			}

			return await CompleteRegistrationAsync(uow, onlineOrder, message, cancellationToken);
		}

		private async Task<(int OnlineOrderId, int Code)> ResumeWithoutBonusesAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			ICreatingOnlineOrder message,
			CancellationToken cancellationToken)
		{
			MindboxOnlineOrderRegistrationPolicy.ResetBonuses(onlineOrder);

			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);

			if(CanApplyBonuses(uow, message))
			{
				await _mindboxOnlineOrderEnqueuer.EnqueueAsync(
					uow,
					onlineOrder,
					DateTime.UtcNow,
					cancellationToken);

				await uow.CommitAsync(cancellationToken);

				Logger.LogInformation(
					"Онлайн-заказ {OnlineOrderId} после снятия бонусов поставлен в очередь Mindbox",
					onlineOrder.Id);
			}

			return await CompleteRegistrationAsync(uow, onlineOrder, message, cancellationToken);
		}

		private async Task<(int OnlineOrderId, int Code)> ResumeBonusRegistrationAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			ICreatingOnlineOrder message,
			CancellationToken cancellationToken)
		{
			if(onlineOrder.MindboxStatus != MindboxCounterpartyOutboxStatus.Sent)
			{
				if(!onlineOrder.MindboxTransactionId.HasValue)
				{
					onlineOrder.MindboxTransactionId = Guid.NewGuid();
					await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
					await uow.CommitAsync(cancellationToken);
				}

				var mindboxResult = await CreateMindboxOrderAsync(uow, onlineOrder, message, cancellationToken);

				if(!mindboxResult.IsSuccess)
				{
					return await HandleMindboxFailureAsync(uow, onlineOrder, mindboxResult, cancellationToken);
				}

				ApplyMindboxSuccess(onlineOrder, mindboxResult);

				LastBonusesWrittenOff = mindboxResult.BonusesWrittenOff;
				LastBonusesToEarn = mindboxResult.BonusesToEarn;

				await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
				await uow.CommitAsync(cancellationToken);
			}
			else
			{
				LastBonusesWrittenOff = onlineOrder.BonusesWrittenOff;
				LastBonusesToEarn = onlineOrder.BonusesToEarn;
			}

			return await CompleteRegistrationAsync(uow, onlineOrder, message, cancellationToken);
		}

		private async Task<(int OnlineOrderId, int Code)> CompleteRegistrationAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			ICreatingOnlineOrder message,
			CancellationToken cancellationToken)
		{
			if(HasCreatedErpOrder(uow, onlineOrder))
			{
				if(MindboxOnlineOrderRegistrationPolicy.ApplyConfirmedBonusesToLinkedOrders(onlineOrder))
				{
					await uow.CommitAsync(cancellationToken);
				}

				LastErrorCode = null;
				LastBonusesWrittenOff = onlineOrder.BonusesWrittenOff;
				LastBonusesToEarn = onlineOrder.BonusesToEarn;

				return (onlineOrder.Id, 200);
			}

			return await FinishRegistrationAsync(uow, onlineOrder, message, cancellationToken);
		}

		private async Task<(int OnlineOrderId, int Code)> FinishRegistrationAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			ICreatingOnlineOrder message,
			CancellationToken cancellationToken)
		{
			var externalOrderId = message.ExternalOrderId;
			var validationResult = _onlineOrderValidatorCreator
				.Create(onlineOrder)
				.Validate(uow);

			if(validationResult.IsFailure)
			{
				Logger.LogInformation("Отправляем онлайн заказ {ExternalOrderId} на ручное...", externalOrderId);
				return (onlineOrder.Id, 200);
			}

			if(onlineOrder.OnlineOrderStatus == OnlineOrderStatus.WaitingForPayment)
			{
				Logger.LogInformation("Пришел онлайн заказ {ExternalOrderId} в ожидании оплаты...", externalOrderId);
				return (onlineOrder.Id, 200);
			}

			Logger.LogInformation("Проводим заказ на основе онлайн заказа {ExternalOrderId} от пользователя {ExternalCounterpartyId}" +
				" клиента {ClientId} с контактным номером {ContactPhone}",
				externalOrderId,
				message.ExternalCounterpartyId,
				message.ErpCounterpartyId,
				message.ContactPhone);

			var orderId = 0;

			try
			{
				orderId = await _orderService.TryCreateOrderFromOnlineOrderAndAcceptAsync(
					uow,
					onlineOrder,
					_routeListService,
					cancellationToken
				);
			}
			catch(Exception e)
			{
				Logger.LogError(
					e,
					"Возникла ошибка при подтверждении заказа на основе онлайн заказа {ExternalOrderId} от пользователя {ExternalCounterpartyId}" +
					" клиента {ClientId} с контактным номером {ContactPhone}",
					externalOrderId,
					message.ExternalCounterpartyId,
					message.ErpCounterpartyId,
					message.ContactPhone);
			}
			finally
			{
				if(orderId == default)
				{
					Logger.LogInformation(
						"Не удалось оформить заказ на основе онлайн заказа {ExternalOrderId} отправляем на ручное...",
						externalOrderId);
				}
				else
				{
					Logger.LogInformation(
						"Онлайн заказ {ExternalOrderId} оформлен в заказ {OrderId}",
						externalOrderId,
						orderId);
				}
			}

			return (onlineOrder.Id, 200);
		}

		private async Task<(int OnlineOrderId, int Code)> HandleMindboxFailureAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			MindboxLoyaltyOrderResult mindboxResult,
			CancellationToken cancellationToken)
		{
			var hasCreatedErpOrder = HasCreatedErpOrder(uow, onlineOrder);

			if(mindboxResult.Outcome == MindboxLoyaltyOrderOutcome.BonusesChanged)
			{
				var mindboxOrderMayExist = onlineOrder.MindboxOrderId > 0
					|| mindboxResult.MindboxOrderId > 0
					|| !string.IsNullOrWhiteSpace(mindboxResult.ProcessingStatus);

				if(mindboxOrderMayExist)
				{
					var cancelResult = await _mindboxLoyaltyOrderService.CancelAsync(
						onlineOrder.Id,
						Guid.NewGuid(),
						cancellationToken);

					if(!MindboxOnlineOrderRegistrationPolicy.IsCancellationConfirmed(cancelResult))
					{
						onlineOrder.MindboxOrderId = mindboxResult.MindboxOrderId ?? onlineOrder.MindboxOrderId;
						onlineOrder.OnlineOrderStatus = OnlineOrderStatus.Canceled;
						onlineOrder.MindboxTransactionId = Guid.NewGuid();
						await MarkMindboxErrorAsync(uow, onlineOrder, mindboxResult, cancellationToken);

						LastErrorCode = "BonusesChanged";
						LastBonusesWrittenOff = 0;
						LastBonusesToEarn = null;

						return (0, 409);
					}
				}

				if(hasCreatedErpOrder)
				{
					onlineOrder.MindboxOrderId = mindboxResult.MindboxOrderId ?? onlineOrder.MindboxOrderId;
					onlineOrder.OnlineOrderStatus = OnlineOrderStatus.Canceled;
					onlineOrder.MindboxTransactionId = Guid.NewGuid();
					await MarkMindboxErrorAsync(uow, onlineOrder, mindboxResult, cancellationToken);
				}
				else
				{
					await DeleteOnlineOrderAsync(uow, onlineOrder, cancellationToken);
				}

				LastErrorCode = "BonusesChanged";
				LastBonusesWrittenOff = 0;
				LastBonusesToEarn = null;

				return (0, 409);
			}

			await MarkMindboxErrorAsync(uow, onlineOrder, mindboxResult, cancellationToken, awaitingClient: true);

			LastErrorCode = "BonusServiceUnavailable";
			LastBonusesWrittenOff = 0;
			LastBonusesToEarn = null;

			return (0, 503);
		}

		private async Task MarkMindboxErrorAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			MindboxLoyaltyOrderResult mindboxResult,
			CancellationToken cancellationToken,
			bool awaitingClient = false)
		{
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Error;
			onlineOrder.MindboxSyncRequestedAt = null;
			onlineOrder.AwaitingClientSince = awaitingClient
				? onlineOrder.AwaitingClientSince ?? DateTime.UtcNow
				: null;
			onlineOrder.MindboxLastAttemptAt = DateTime.UtcNow;
			onlineOrder.MindboxAttempts += 1;
			onlineOrder.MindboxLastHttpStatusCode = mindboxResult.HttpStatusCode;
			onlineOrder.MindboxLastStatus = mindboxResult.Status;
			onlineOrder.MindboxLastErrorId = mindboxResult.ErrorId;
			onlineOrder.MindboxLastError = BuildMindboxError(mindboxResult);

			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}

		private async Task DeleteOnlineOrderAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken)
		{
			try
			{
				uow.Session.Delete(onlineOrder);
				await uow.CommitAsync(cancellationToken);
			}
			catch(Exception e)
			{
				Logger.LogError(e, "Не удалось удалить онлайн заказ {OnlineOrderId} после ошибки Mindbox", onlineOrder.Id);
			}
		}

		private static void ApplyMindboxSuccess(OnlineOrder onlineOrder, MindboxLoyaltyOrderResult mindboxResult)
		{
			onlineOrder.MindboxOrderId = mindboxResult.MindboxOrderId;
			onlineOrder.BonusesWrittenOff = mindboxResult.BonusesWrittenOff;
			onlineOrder.BonusesToEarn = mindboxResult.BonusesToEarn;
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
			onlineOrder.MindboxSyncRequestedAt = null;
			onlineOrder.MindboxLastAttemptAt = DateTime.UtcNow;
			onlineOrder.MindboxLastHttpStatusCode = mindboxResult.HttpStatusCode;
			onlineOrder.MindboxLastStatus = mindboxResult.Status;
			onlineOrder.MindboxLastErrorId = mindboxResult.ErrorId;
			onlineOrder.MindboxLastError = null;
			onlineOrder.AwaitingClientSince = null;
			onlineOrder.MindboxAttempts = 0;
		}

		private static string BuildMindboxError(MindboxLoyaltyOrderResult mindboxResult)
		{
			var parts = new List<string>();

			if(mindboxResult.HttpStatusCode != 0)
			{
				parts.Add($"httpCode={mindboxResult.HttpStatusCode}");
			}

			if(!string.IsNullOrWhiteSpace(mindboxResult.Status))
			{
				parts.Add($"status={mindboxResult.Status}");
			}

			if(!string.IsNullOrWhiteSpace(mindboxResult.ErrorMessage))
			{
				parts.Add(mindboxResult.ErrorMessage);
			}

			if(!string.IsNullOrWhiteSpace(mindboxResult.ErrorId))
			{
				parts.Add($"errorId={mindboxResult.ErrorId}");
			}

			var error = string.Join("; ", parts);

			return error.Length <= 2000 ? error : error.Substring(0, 2000);
		}

		private static bool HasCreatedErpOrder(IUnitOfWork uow, OnlineOrder onlineOrder)
		{
			if(onlineOrder.Orders?.Any() == true)
			{
				return true;
			}

			return uow.GetAll<Order>()
				.Any(order => order.OnlineOrder != null && order.OnlineOrder.Id == onlineOrder.Id);
		}

		private async Task<MindboxLoyaltyOrderResult> CreateMindboxOrderAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			ICreatingOnlineOrder message,
			CancellationToken cancellationToken)
		{
			var counterpartyId = onlineOrder.CounterpartyId ?? message.ErpCounterpartyId ?? 0;
			var lines = new List<MindboxLoyaltyOrderLine>();
			var lineNumber = 0;
			var lineStatus = onlineOrder.OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				&& onlineOrder.OnlineOrderPaymentStatus == OnlineOrderPaymentStatus.UnPaid
					? "WaitingForPayment"
					: "Created";

			foreach(var item in onlineOrder.OnlineOrderItems.Where(item => !IsDeliveryItem(item.NomenclatureId)).OrderBy(item => item.Id))
			{
				var product = item.PromoSet is not null
					? MindboxItemIdBuilder.Build(item.PromoSet)
					: item.Nomenclature is not null
						? MindboxItemIdBuilder.Build(item.Nomenclature)
						: null;

				if(product is null)
				{
					continue;
				}

				lineNumber++;

				lines.Add(new MindboxLoyaltyOrderLine
				{
					LineId = item.Id.ToString(),
					LineNumber = lineNumber,
					Product = new MindboxProduct
					{
						Ids = new Dictionary<string, string>(StringComparer.Ordinal)
						{
							[_mindboxSettings.BonusItemIdName] = product
						}
					},
					Quantity = item.Count,
					QuantityType = "int",
					BasePricePerItem = item.PriceWithoutBonuses
						?? (item.Count == 0
							? 0
							: Math.Round((item.CurrentSum + item.BonusesWrittenOff) / item.Count, 2)),
					Status = new MindboxLoyaltyOrderLineStatus
					{
						Ids = new MindboxLoyaltyOrderLineStatusIds
						{
							ExternalId = lineStatus
						}
					}
				});
			}

			if(onlineOrder is OnlineOrderV2 onlineOrderV2)
			{
				foreach(var promoSet in onlineOrderV2.PromoSets.OrderBy(promoSet => promoSet.Id))
				{
					var product = promoSet.PromoSet is null
						? null
						: MindboxItemIdBuilder.Build(promoSet.PromoSet);

					if(product is null)
					{
						continue;
					}

					lineNumber++;

					lines.Add(new MindboxLoyaltyOrderLine
					{
						LineId = promoSet.Id.ToString(),
						LineNumber = lineNumber,
						Product = new MindboxProduct
						{
							Ids = new Dictionary<string, string>(StringComparer.Ordinal)
							{
								[_mindboxSettings.BonusItemIdName] = product
							}
						},
						Quantity = promoSet.Count,
						QuantityType = "int",
						BasePricePerItem = promoSet.Price,
						Status = new MindboxLoyaltyOrderLineStatus
						{
							Ids = new MindboxLoyaltyOrderLineStatusIds
							{
								ExternalId = lineStatus
							}
						}
					});
				}
			}

			var deliveryCost = onlineOrder.OnlineOrderItems
				.Where(item => IsDeliveryItem(item.NomenclatureId))
				.Sum(item => item.CurrentSum);

			var balanceTypeIds = new Dictionary<string, string>(StringComparer.Ordinal);

			if(!string.IsNullOrWhiteSpace(_mindboxSettings.BonusBalanceSystemName))
			{
				balanceTypeIds["systemName"] = _mindboxSettings.BonusBalanceSystemName;
			}

			var request = new MindboxLoyaltyOrderRequest
			{
				Customer = new MindboxLoyaltyOrderCustomer
				{
					Ids = MindboxIdentifierBuilder.BuildCustomerIds(
						_mindboxSettings,
						counterpartyId)
				},
				Order = new MindboxLoyaltyOrder
				{
					Ids = MindboxIdentifierBuilder.BuildOrderIds(_mindboxSettings, onlineOrder.Id),
					DeliveryCost = deliveryCost,
					TotalPrice = onlineOrder.OnlineOrderSum,
					BonusPoints = new List<MindboxAuthorizedCartBonusPoint>
					{
						new()
						{
							Amount = onlineOrder.BonusesWrittenOff,
							BalanceType = new MindboxAuthorizedCartBalanceType
							{
								Ids = balanceTypeIds
							}
						}
					},
					Lines = lines
				}
			};

			return await _mindboxLoyaltyOrderService.CreateAsync(
				request,
				onlineOrder.Id,
				onlineOrder.ExternalOrderId,
				counterpartyId,
				onlineOrder.MindboxTransactionId.Value,
				cancellationToken);
		}

		private bool CanApplyBonuses(IUnitOfWork uow, ICreatingOnlineOrder message)
		{
			if(message.Source != Vodovoz.Core.Domain.Clients.Source.MobileApp
				|| !IsBonusProgramEnabled(message.ErpCounterpartyId ?? 0))
			{
				return false;
			}

			var state = uow.Session.Get<Vodovoz.Core.Domain.Clients.Mindbox.MindboxCounterpartyState>(
				message.ErpCounterpartyId ?? 0);

			return state?.Status == Vodovoz.Core.Domain.Clients.Mindbox.MindboxCounterpartyOutboxStatus.Sent;
		}

		private bool IsBonusProgramEnabled(int counterpartyId)
		{
			if(!_mindboxSettings.BonusProgramEnabled)
			{
				return false;
			}

			var mode = _mindboxSettings.BonusProgramMode?.Trim();

			if(string.Equals(mode, "All", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}

			if(!string.Equals(mode, "Clients", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}

			return (_mindboxSettings.BonusProgramClientIds ?? string.Empty)
				.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
				.Select(value => int.TryParse(value, out var id) ? id : (int?)null)
				.Where(id => id.HasValue)
				.Select(id => id.Value)
				.Contains(counterpartyId);
		}

		private bool IsDeliveryItem(int? nomenclatureId)
		{
			if(nomenclatureId is null)
			{
				return false;
			}

			return nomenclatureId == _nomenclatureSettings.PaidDeliveryNomenclatureId
				|| nomenclatureId == _nomenclatureSettings.FastDeliveryNomenclatureId
				|| _nomenclatureSettings.PaidDeliveriesNomenclaturesIds?.Contains(nomenclatureId.Value) == true;
		}

		private OnlineOrderDuplicateProcess? NeedSpecialProcessingDuplicate(IUnitOfWork uow, OnlineOrder onlineOrder)
		{
			// Необходимо сделать асинхронным
			var clientOnlineOrdersDuplicates = _onlineOrderRepository.GetOnlineOrdersDuplicates(
				uow, 
				onlineOrder, 
				DateTime.Today
			);

			var needCancel = false;
			var toManualProcessing = false;

			foreach(var duplicateOrder in clientOnlineOrdersDuplicates)
			{
				if(duplicateOrder.OnlineOrderStatus == OnlineOrderStatus.Canceled)
				{
					continue;
				}

				if(duplicateOrder.OnlineOrderPaymentType == onlineOrder.OnlineOrderPaymentType
					&& duplicateOrder.OnlinePayment == onlineOrder.OnlinePayment)
				{
					needCancel = true;
				}

				if(duplicateOrder.OnlineOrderPaymentType != onlineOrder.OnlineOrderPaymentType
					|| duplicateOrder.OnlinePayment != onlineOrder.OnlinePayment)
				{
					toManualProcessing = true;
				}
			}

			if(needCancel)
			{
				return OnlineOrderDuplicateProcess.NeedCancel;
			}
			
			if(toManualProcessing)
			{
				return OnlineOrderDuplicateProcess.ToManualProcessing;
			}

			return null;
		}
	}
}
