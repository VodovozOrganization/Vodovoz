using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CustomerNotifications.Contracts;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using ResourceLocker.Library.Factories;
using Vodovoz.Core.Domain.Orders.OrderEnums;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Sale;
using VodovozBusiness.Services.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <inheritdoc cref="IRecurrentPaymentChargeProcessor"/>
	public class RecurrentPaymentChargeProcessor : IRecurrentPaymentChargeProcessor
	{
		private const string ResourceKeyFormat = "autoorder-charge-onlineorder-{0}";

		private readonly ILogger<RecurrentPaymentChargeProcessor> _logger;
		private readonly IAutoOrderChargingSettings _settings;
		private readonly IAutoOrderChargeScheduleSelector _scheduleSelector;
		private readonly IRecurrentPaymentChargeService _chargeService;
		private readonly IRecurrentPaymentDeclineResolver _declineResolver;
		private readonly IOnlineOrderTemplateStatusHandler _templateStatusHandler;
		private readonly IRecurrentPaymentChargeSuccessHandler _successHandler;
		private readonly IGenericRepository<RecurrentPaymentChargeAttempt> _attemptRepository;
		private readonly IOutboxNotificationPublisher<CustomerNotificationDomainEvent> _notificationPublisher;
		private readonly IResourceLockerFactory _resourceLockerFactory;

		public RecurrentPaymentChargeProcessor(
			ILogger<RecurrentPaymentChargeProcessor> logger,
			IAutoOrderChargingSettings settings,
			IAutoOrderChargeScheduleSelector scheduleSelector,
			IRecurrentPaymentChargeService chargeService,
			IRecurrentPaymentDeclineResolver declineResolver,
			IOnlineOrderTemplateStatusHandler templateStatusHandler,
			IRecurrentPaymentChargeSuccessHandler successHandler,
			IGenericRepository<RecurrentPaymentChargeAttempt> attemptRepository,
			IOutboxNotificationPublisher<CustomerNotificationDomainEvent> notificationPublisher,
			IResourceLockerFactory resourceLockerFactory)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_scheduleSelector = scheduleSelector ?? throw new ArgumentNullException(nameof(scheduleSelector));
			_chargeService = chargeService ?? throw new ArgumentNullException(nameof(chargeService));
			_declineResolver = declineResolver ?? throw new ArgumentNullException(nameof(declineResolver));
			_templateStatusHandler = templateStatusHandler ?? throw new ArgumentNullException(nameof(templateStatusHandler));
			_successHandler = successHandler ?? throw new ArgumentNullException(nameof(successHandler));
			_attemptRepository = attemptRepository ?? throw new ArgumentNullException(nameof(attemptRepository));
			_notificationPublisher = notificationPublisher
				?? throw new ArgumentNullException(nameof(notificationPublisher));
			_resourceLockerFactory = resourceLockerFactory ?? throw new ArgumentNullException(nameof(resourceLockerFactory));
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
			var resourceKey = string.Format(ResourceKeyFormat, onlineOrder.Id);
			await using var resourceLocker = _resourceLockerFactory.Create(resourceKey);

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
					.Value ?? Enumerable.Empty<RecurrentPaymentChargeAttempt>();

				var attemptedAttemptNumbers = attempts
					.Select(x => x.AttemptNumber)
					.ToList();

				var dueAttemptNumber = _scheduleSelector.GetDueAttemptNumber(onlineOrder, attemptedAttemptNumbers, now);

				if(dueAttemptNumber is null)
				{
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

			if(chargeResult.Outcome == RecurrentPaymentChargeOutcome.Declined
				|| chargeResult.Outcome == RecurrentPaymentChargeOutcome.ThreeDsRequired)
			{
				decline = await TryResolveDeclineAsync(uow, onlineOrder, chargeResult, cancellationToken);
			}

			await SaveChargeAttemptSafelyAsync(uow, onlineOrder, attemptNumber, now, chargeResult, decline, cancellationToken);

			var timelineAttemptsCount = _scheduleSelector.GetTimelineAttemptsCount();
			var isLastAttempt = timelineAttemptsCount > 0 && attemptNumber >= timelineAttemptsCount;

			switch(chargeResult.Outcome)
			{
				case RecurrentPaymentChargeOutcome.Charged:
					await _successHandler.HandleAsync(uow, onlineOrder, cancellationToken);
					break;

				case RecurrentPaymentChargeOutcome.Declined:
					await HandleDeclinedAsync(uow, onlineOrder, attemptNumber, decline, isLastAttempt, cancellationToken);
					break;

				case RecurrentPaymentChargeOutcome.ThreeDsRequired:
					await MoveTemplateToPaymentProblemAndNotifyAsync(uow, onlineOrder, cancellationToken);
					break;

				case RecurrentPaymentChargeOutcome.TechnicalError:
					// ретраи с тем же X-Request-ID уже выполнены внутри сервиса списания (ТЗ 5904, п.3.4)
					if(isLastAttempt)
					{
						// ТЗ 5904, п.3.4: статус шаблона не трогаем, заказ - в ручную обработку (статус New);
						// ошибка уходит в мониторинг через сигнал воркеру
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
			// шаблон в PaymentProblem, заказ - в ручную обработку (статус New)
			if(decline?.DeclineType == CloudPaymentsDeclineType.Hard || isLastAttempt)
			{
				await MoveTemplateToPaymentProblemAndNotifyAsync(uow, onlineOrder, cancellationToken);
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

		private async Task MoveTemplateToPaymentProblemAndNotifyAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken)
		{
			var template = onlineOrder.Template;

			if(template is null)
			{
				return;
			}

			var statusResult = await _templateStatusHandler.MoveToPaymentProblemAsync(uow, template, cancellationToken);

			if(statusResult.IsFailure)
			{
				_logger.LogWarning(
					"Не удалось перевести шаблон {TemplateId} в PaymentProblem после неудачного списания: {Errors}",
					template.Id,
					statusResult.GetNumberingErrorsString());
			}

			onlineOrder.OnlineOrderStatus = OnlineOrderStatus.New;

			await TryPublishNotificationAsync(
				uow,
				onlineOrder.Id,
				CustomerNotificationEventType.UnableProcessPaymentForAutoOrder,
				cancellationToken);
		}

		private async Task<CloudPaymentsDecline> TryResolveDeclineAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			RecurrentPaymentChargeResult chargeResult,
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
			RecurrentPaymentChargeResult chargeResult,
			CloudPaymentsDecline decline,
			CancellationToken cancellationToken)
		{
			try
			{
				var template = onlineOrder.Template;

				var attempt = RecurrentPaymentChargeAttempt.Create(
					template?.Id ?? 0,
					onlineOrder.Id,
					attemptNumber,
					RecurrentPaymentChargeAttemptInitiator.Service,
					null,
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

				if(chargeResult.Outcome == RecurrentPaymentChargeOutcome.TechnicalError)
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
