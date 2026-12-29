using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CustomerNotifications.Contracts;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using ResourceLocker.Library.Factories;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Sale;
using VodovozBusiness.Factories;
using VodovozBusiness.Services.Orders;
using VodovozBusiness.Services.Payments.PaymentsByToken;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <inheritdoc cref="IPaymentByTokenChargeProcessor"/>
	public class PaymentByTokenChargeProcessor : IPaymentByTokenChargeProcessor
	{
		private readonly ILogger<PaymentByTokenChargeProcessor> _logger;
		private readonly IAutoOrderChargingSettings _settings;
		private readonly IAutoOrderChargeScheduleSelector _scheduleSelector;
		private readonly IPaymentByTokenChargeService _chargeService;
		private readonly IPaymentByTokenDeclineResolver _declineResolver;
		private readonly IPaymentByTokenChargeSuccessHandler _successHandler;
		private readonly IGenericRepository<PaymentByTokenChargeAttempt> _attemptRepository;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _notificationPublisher;
		private readonly IResourceLockerFactory _resourceLockerFactory;
		private readonly IOnlineOrderTemplatePriceUpdater _templatePriceUpdater;
		private readonly IOnlineOrderChargePreparer _chargePreparer;
		private readonly IOnlineOrderValidatorCreator _onlineOrderValidatorCreator;
		private readonly IOnlineOrderStateHandler _onlineOrderStateHandler;

		public PaymentByTokenChargeProcessor(
			ILogger<PaymentByTokenChargeProcessor> logger,
			IAutoOrderChargingSettings settings,
			IAutoOrderChargeScheduleSelector scheduleSelector,
			IPaymentByTokenChargeService chargeService,
			IPaymentByTokenDeclineResolver declineResolver,
			IPaymentByTokenChargeSuccessHandler successHandler,
			IGenericRepository<PaymentByTokenChargeAttempt> attemptRepository,
			IOutboxNotificationPublisher<CustomerNotificationDomainEvent> notificationPublisher,
			IResourceLockerFactory resourceLockerFactory,
			IOnlineOrderTemplatePriceUpdater templatePriceUpdater,
			IOnlineOrderChargePreparer chargePreparer,
			IOnlineOrderValidatorCreator onlineOrderValidatorCreator,
			IOnlineOrderStateHandler onlineOrderStateHandler)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_scheduleSelector = scheduleSelector ?? throw new ArgumentNullException(nameof(scheduleSelector));
			_chargeService = chargeService ?? throw new ArgumentNullException(nameof(chargeService));
			_declineResolver = declineResolver ?? throw new ArgumentNullException(nameof(declineResolver));
			_successHandler = successHandler ?? throw new ArgumentNullException(nameof(successHandler));
			_attemptRepository = attemptRepository ?? throw new ArgumentNullException(nameof(attemptRepository));
			_notificationPublisher = notificationPublisher
				?? throw new ArgumentNullException(nameof(notificationPublisher));
			_resourceLockerFactory = resourceLockerFactory ?? throw new ArgumentNullException(nameof(resourceLockerFactory));
			_templatePriceUpdater = templatePriceUpdater ?? throw new ArgumentNullException(nameof(templatePriceUpdater));
			_chargePreparer = chargePreparer ?? throw new ArgumentNullException(nameof(chargePreparer));
			_onlineOrderValidatorCreator = onlineOrderValidatorCreator ?? throw new ArgumentNullException(nameof(onlineOrderValidatorCreator));
			_onlineOrderStateHandler = onlineOrderStateHandler ?? throw new ArgumentNullException(nameof(onlineOrderStateHandler));
		}

		/// <inheritdoc/>
		public async Task<AutoOrderChargeProcessingResult> ProcessAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			DateTime now,
			CancellationToken cancellationToken
			)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			var lockTimeout = TimeSpan.FromSeconds(_settings.ResourceLockTimeoutSeconds);
			await using var resourceLocker = _resourceLockerFactory
				.Create(AutoOrderChargeResourceLockerKeyBuilder.Build(onlineOrder.Id));

			var lockResult = await resourceLocker.TryLockResourceAsync(lockTimeout);

			if(!lockResult.IsSuccess)
			{
				// лок - оптимизация от параллельной обработки, а не гарантия: основную защиту дают
				// журнал попыток и X-Request-ID в CloudPayments. Пропускаем заказ до следующей обработки
				_logger.LogWarning(
					"Не удалось захватить блокировку списания по заказу {OnlineOrderId}: {ErrorMessage}",
					onlineOrder.Id,
					lockResult.ErrorMessage);

				return AutoOrderChargeProcessingResult.Done;
			}

			try
			{
				var attempts = (await _attemptRepository.GetAsync(
					uow,
					x => x.OnlineOrderId == onlineOrder.Id,
					cancellationToken: cancellationToken))
					.Value ?? Enumerable.Empty<PaymentByTokenChargeAttempt>();

				var attemptedAttemptNumbers = attempts
					.Select(x => x.AttemptNumber)
					.ToList();

				var dueAttemptNumber = _scheduleSelector.GetDueAttemptNumber(onlineOrder, attemptedAttemptNumbers, now);

				if(dueAttemptNumber is null)
				{
					return AutoOrderChargeProcessingResult.Done;
				}

				// перед списанием обновляем цены шаблона, готовим заказ и проверяем его
				if(onlineOrder.Template is not null)
				{
					await _templatePriceUpdater.UpdateTemplatePricesAsync(uow, onlineOrder.Template, cancellationToken);
				}

				await _chargePreparer.PrepareForChargeAsync(uow, onlineOrder, cancellationToken);

				var validationResult = _onlineOrderValidatorCreator
					.Create(onlineOrder)
					.Validate(uow, checkPerformedOrders: true);

				if(validationResult.IsFailure)
				{
					_logger.LogWarning(
						"Автозаказ {OnlineOrderId} не прошёл проверку перед списанием, отправляем на ручную обработку: {Errors}",
						onlineOrder.Id,
						validationResult.GetErrorsString());

					_onlineOrderStateHandler.AutoOrderToRequiresAttention(uow, onlineOrder);
					await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);

					return AutoOrderChargeProcessingResult.Done;
				}

				return await ChargeAsync(uow, onlineOrder, dueAttemptNumber.Value, now, cancellationToken);
			}
			finally
			{
				await resourceLocker.ReleaseLockResourceAsync();
			}
		}

		private async Task<AutoOrderChargeProcessingResult> ChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int attemptNumber,
			DateTime now,
			CancellationToken cancellationToken
			)
		{
			var chargeResult = await _chargeService.TryChargeAsync(uow, onlineOrder, attemptNumber, cancellationToken);

			CloudPaymentsDecline decline = null;

			if(chargeResult.Outcome == PaymentByTokenChargeOutcome.Declined
				|| chargeResult.Outcome == PaymentByTokenChargeOutcome.ThreeDsRequired)
			{
				decline = await TryResolveDeclineAsync(uow, onlineOrder, chargeResult, cancellationToken);
			}

			await SaveChargeAttemptSafelyAsync(uow, onlineOrder, attemptNumber, now, chargeResult, decline, cancellationToken);

			var timelineAttemptsCount = _scheduleSelector.GetTimelineAttemptsCount();
			var isLastAttempt = timelineAttemptsCount > 0 && attemptNumber >= timelineAttemptsCount;

			switch(chargeResult.Outcome)
			{
				case PaymentByTokenChargeOutcome.Charged:
					await _successHandler.HandleAsync(uow, onlineOrder, cancellationToken);
					break;

				case PaymentByTokenChargeOutcome.Declined:
					await HandleDeclinedAsync(uow, onlineOrder, attemptNumber, decline, isLastAttempt, cancellationToken);
					break;

				case PaymentByTokenChargeOutcome.ThreeDsRequired:
					await MarkPaymentProblemAndNotifyAsync(uow, onlineOrder, isHardDecline: true, cancellationToken);
					break;

				case PaymentByTokenChargeOutcome.TechnicalError:
					if(isLastAttempt)
					{
						// ТЗ 5904, п.3.4: статус шаблона и токен не трогаем, заказ - в ручную обработку (статус New);
						// ошибка уходит в мониторинг через сигнал воркеру
						onlineOrder.OnlineOrderPaymentStatus = OnlineOrderPaymentStatus.AutoOrderPaymentProblem;
						onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;

						_logger.LogError(
							"Техническая ошибка списания после последней попытки по онлайн заказу {OnlineOrderId} (автозаказ {TemplateId}): заказ отправлен на ручную обработку",
							onlineOrder.Id,
							onlineOrder.Template?.Id);

						return AutoOrderChargeProcessingResult.TechnicalErrorAfterLastAttempt;
					}

					// слот помечен записанной попыткой, повторится по таймлайну
					break;
			}

			return AutoOrderChargeProcessingResult.Done;
		}

		private async Task HandleDeclinedAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int attemptNumber,
			CloudPaymentsDecline decline,
			bool isLastAttempt,
			CancellationToken cancellationToken
			)
		{
			// жесткий отказ, либо мягкий отказ на последней попытке таймлайна (= жесткий):
			// заказ - в ручную обработку (статус New) с проблемой списания,
			// при жестком отказе токен помечается Problem
			if(decline?.DeclineType == CloudPaymentsDeclineType.Hard || isLastAttempt)
			{
				await MarkPaymentProblemAndNotifyAsync(
					uow,
					onlineOrder,
					decline?.DeclineType == CloudPaymentsDeclineType.Hard,
					cancellationToken);
				return;
			}

			// мягкий отказ: пуш только про первую неуспешную попытку
			if(attemptNumber == 1)
			{
				await TryPublishNotificationAsync(
					uow,
					onlineOrder.Id,
					CustomerNotificationEventType.FirstUnsuccessfulChargeAttempt,
					cancellationToken);
			}
		}

		private async Task MarkPaymentProblemAndNotifyAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			bool isHardDecline,
			CancellationToken cancellationToken)
		{
			var template = onlineOrder.Template;

			onlineOrder.OnlineOrderPaymentStatus = OnlineOrderPaymentStatus.AutoOrderPaymentProblem;
			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;

			// при жестком отказе токен испорчен — помечаем Problem и поднимаем шаблон в "требует внимания"
			if(isHardDecline && template is not null)
			{
				template.ToPaymentProblemAttention();
				await uow.SaveAsync(template, cancellationToken: cancellationToken);

				if(template.PaymentByToken is not null)
				{
					await uow.SaveAsync(template.PaymentByToken, cancellationToken: cancellationToken);
				}
			}

			await TryPublishNotificationAsync(
				uow,
				onlineOrder.Id,
				CustomerNotificationEventType.UnableProcessPaymentForAutoOrder,
				cancellationToken);
		}

		private async Task<CloudPaymentsDecline> TryResolveDeclineAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			PaymentByTokenChargeResult chargeResult,
			CancellationToken cancellationToken)
		{
			try
			{
				return await _declineResolver.ResolveAsync(uow, chargeResult, cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Не удалось определить тип отказа для заказа {OnlineOrderId}", onlineOrder.Id);
				return null;
			}
		}

		private async Task SaveChargeAttemptSafelyAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int attemptNumber,
			DateTime now,
			PaymentByTokenChargeResult chargeResult,
			CloudPaymentsDecline decline,
			CancellationToken cancellationToken)
		{
			try
			{
				var template = onlineOrder.Template;

				var attempt = PaymentByTokenChargeAttempt.Create(
					template?.Id ?? 0,
					onlineOrder.Id,
					attemptNumber,
					PaymentByTokenChargeAttemptInitiator.Service,
					null,
					chargeResult.OrganizationId,
					onlineOrder.OnlineOrderSum,
					chargeResult.Outcome,
					now);

				if(chargeResult.TransactionId.HasValue)
				{
					attempt.TransactionId = chargeResult.TransactionId;
				}

				if(decline != null)
				{
					attempt.Decline = decline;
				}

				if(chargeResult.Outcome == PaymentByTokenChargeOutcome.TechnicalError)
				{
					attempt.ErrorMessage = chargeResult.Message;
				}

				await uow.SaveAsync(attempt, cancellationToken: cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				// сбой журнала попыток не должен ронять обработку заказа
				_logger.LogError(ex, "Не удалось сохранить журнал попытки списания для заказа {OnlineOrderId}", onlineOrder.Id);
			}
		}

		private async Task TryPublishNotificationAsync(
			IUnitOfWork uow,
			int onlineOrderId,
			CustomerNotificationEventType eventType,
			CancellationToken cancellationToken)
		{
			try
			{
				var notificationEvent = new CustomerNotificationDomainEvent(eventType, onlineOrderId: onlineOrderId);
				await _notificationPublisher.TryPublishAsync(uow, notificationEvent, cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				// сбой пуша не должен ронять обработку списания
				_logger.LogError(
					ex,
					"Не удалось поставить пуш {EventType} по заказу {OnlineOrderId}",
					eventType,
					onlineOrderId);
			}
		}
	}
}
