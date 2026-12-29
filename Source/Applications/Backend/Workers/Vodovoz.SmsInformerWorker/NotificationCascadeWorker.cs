using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Sms.External.Interface;
using Vodovoz.Domain.Notifications;
using Vodovoz.Domain.Sms;
using Vodovoz.EntityRepositories.Notifications;
using Vodovoz.EntityRepositories.SmsNotifications;
using Vodovoz.Infrastructure;
using Vodovoz.SmsInformerWorker.Options;
using Vodovoz.SmsInformerWorker.Services;
using Vodovoz.Services;
using Vodovoz.Zabbix.Sender;

namespace Vodovoz.SmsInformerWorker
{
	/// <summary>
	/// Проходит по очереди уведомлений и доставляет их каскадом каналов:
	/// следующий канал используется только если предыдущий не подтвердил отправку.
	/// </summary>
	internal sealed class NotificationCascadeWorker : TimerBackgroundServiceBase
	{
		/// <summary>
		/// Сколько уведомлений разбираем за один проход
		/// </summary>
		private const int _batchSize = 50;

		/// <summary>
		/// Через сколько повторяем отложенное уведомление, если канал не сообщил своё время повтора
		/// </summary>
		private static readonly TimeSpan _defaultRetryDelay = TimeSpan.FromMinutes(5);

		private readonly ILogger<NotificationCascadeWorker> _logger;
		private readonly IServiceScopeFactory _serviceScopeFactory;
		private readonly ISmsBalanceNotifier _smsBalanceNotifier;
		private readonly ILowBalanceNotificationService _lowBalanceNotificationService;
		private readonly INotificationCascadeSettings _channelSettings;

		private bool _sendingInProgress;

		public NotificationCascadeWorker(
			IOptions<SmsInformerOptions> options,
			ILogger<NotificationCascadeWorker> logger,
			IServiceScopeFactory serviceScopeFactory,
			ISmsBalanceNotifier smsBalanceNotifier,
			ILowBalanceNotificationService lowBalanceNotificationService,
			INotificationCascadeSettings channelSettings)
		{
			if(options is null)
			{
				throw new ArgumentNullException(nameof(options));
			}

			Interval = options.Value.SmsScanInterval;

			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
			_smsBalanceNotifier = smsBalanceNotifier ?? throw new ArgumentNullException(nameof(smsBalanceNotifier));
			_lowBalanceNotificationService = lowBalanceNotificationService
				?? throw new ArgumentNullException(nameof(lowBalanceNotificationService));
			_channelSettings = channelSettings ?? throw new ArgumentNullException(nameof(channelSettings));


			_smsBalanceNotifier.OnBalanceChange -= _lowBalanceNotificationService.BalanceNotifierOnBalanceChange;
			_smsBalanceNotifier.OnBalanceChange += _lowBalanceNotificationService.BalanceNotifierOnBalanceChange;

			_logger.LogInformation(
				"Запущена каскадная доставка уведомлений. Проверка очереди каждые {ScanInterval} сек.",
				Interval.TotalSeconds);
		}

		protected override TimeSpan Interval { get; }

		protected override async Task DoWork(CancellationToken stoppingToken)
		{
			if(_sendingInProgress)
			{
				_logger.LogWarning("Отменён проход по очереди: предыдущий проход ещё не завершён");
				return;
			}

			_sendingInProgress = true;

			try
			{
				using var scope = _serviceScopeFactory.CreateScope();

				var serviceProvider = scope.ServiceProvider;

				await serviceProvider
					.GetRequiredService<IZabbixSender>()
					.SendIsHealthyAsync(nameof(NotificationCascadeWorker), stoppingToken);

				var unitOfWorkFactory = serviceProvider.GetRequiredService<IUnitOfWorkFactory>();
				var cascade = serviceProvider.GetRequiredService<INotificationCascade>();
				var notificationRepository = serviceProvider.GetRequiredService<ISmsNotificationRepository>();
				var messengerAccountRepository = serviceProvider.GetRequiredService<IMessengerAccountRepository>();

				using var unitOfWork = unitOfWorkFactory.CreateWithoutRoot(nameof(NotificationCascadeWorker));

				var notifications = notificationRepository
					.GetNotificationsForCascade(unitOfWork, DateTime.Now, _batchSize)
					.ToList();

				if(notifications.Count == 0)
				{
					return;
				}

				foreach(var notification in notifications)
				{
					stoppingToken.ThrowIfCancellationRequested();

					await ProcessNotificationAsync(
						unitOfWork,
						cascade,
						notificationRepository,
						messengerAccountRepository,
						notification,
						stoppingToken);
				}

				unitOfWork.Commit();
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogCritical(ex, "Необработанная ошибка при каскадной доставке уведомлений");
			}
			finally
			{
				_sendingInProgress = false;
			}
		}

		private async Task ProcessNotificationAsync(
			IUnitOfWork unitOfWork,
			INotificationCascade cascade,
			ISmsNotificationRepository notificationRepository,
			IMessengerAccountRepository messengerAccountRepository,
			SmsNotification notification,
			CancellationToken cancellationToken)
		{
			var recipient = BuildRecipient(unitOfWork, messengerAccountRepository, notification);

			var message = new NotificationDeliveryMessage(
				notification.Id,
				notification.MessageText,
				notification.ExpiredTime);

			var skipChannels = BuildSkipChannels(unitOfWork, notificationRepository, notification);

			NotificationCascadeResult result;

			try
			{
				result = await cascade.DeliverAsync(message, recipient, skipChannels, cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Ошибка каскадной доставки уведомления {NotificationId}. Попробуем на следующем проходе",
					notification.Id);

				return;
			}

			SaveAttempts(unitOfWork, notification, result);
			ApplyResult(notification, result);

			await DeactivateUnavailableBindingsAsync(
				unitOfWork,
				messengerAccountRepository,
				recipient,
				result,
				cancellationToken);

			unitOfWork.Save(notification);

			_logger.LogInformation(
				"Уведомление {NotificationId}: {Result}, попыток в проходе {AttemptsCount}",
				notification.Id,
				result,
				result.Attempts.Count);
		}

		/// <summary>
		/// Если канал сообщил, что получатель недоступен навсегда (бот заблокирован, диалог удалён),
		/// снимаем привязку к этому каналу, чтобы каскад больше не тратил на него попытки
		/// </summary>
		private async Task DeactivateUnavailableBindingsAsync(
			IUnitOfWork unitOfWork,
			IMessengerAccountRepository messengerAccountRepository,
			NotificationRecipient recipient,
			NotificationCascadeResult result,
			CancellationToken cancellationToken)
		{
			foreach(var attempt in result.Attempts)
			{
				if(!attempt.IsRecipientUnavailable)
				{
					continue;
				}

				var externalUserId = recipient.GetMessengerAccount(attempt.ChannelKind);

				if(string.IsNullOrWhiteSpace(externalUserId))
				{
					continue;
				}

				var account = messengerAccountRepository.GetByChannelAndExternalUserId(
					unitOfWork,
					attempt.ChannelKind,
					externalUserId);

				if(account is null || !account.IsActive)
				{
					continue;
				}

				account.IsActive = false;

				await unitOfWork.SaveAsync(account, cancellationToken: cancellationToken);

				_logger.LogWarning(
					"Канал {Channel} сообщил, что получатель {ExternalUserId} недоступен. Привязка отключена",
					attempt.ChannelKind,
					externalUserId);
			}
		}

		/// <summary>
		/// Собирает получателя: номер телефона из уведомления и действующие привязки к мессенджерам
		/// </summary>
		private NotificationRecipient BuildRecipient(
			IUnitOfWork unitOfWork,
			IMessengerAccountRepository messengerAccountRepository,
			SmsNotification notification)
		{
			var phone = notification.MobilePhone;

			var messengerAccounts = string.IsNullOrWhiteSpace(phone)
				? null
				: messengerAccountRepository.GetActiveAccountsByPhone(unitOfWork, phone);

			var phoneRegisteredInMessengerAccounts = !string.IsNullOrWhiteSpace(phone)
				&& messengerAccountRepository.HasAccountsByPhone(unitOfWork, phone);

			return new NotificationRecipient(
				phone,
				GetCounterpartyId(notification),
				messengerAccounts,
				phoneRegisteredInMessengerAccounts: phoneRegisteredInMessengerAccounts);
		}

		private static int? GetCounterpartyId(SmsNotification notification)
		{
			switch(notification)
			{
				case NewClientSmsNotification newClient:
					return newClient.Counterparty?.Id;
				case CourierOnTheWaySmsNotification courierOnTheWay:
					return courierOnTheWay.Counterparty?.Id;
				case UndeliveryNotApprovedSmsNotification undelivery:
					return undelivery.Counterparty?.Id;
				default:
					return null;
			}
		}

		/// <summary>
		/// Для отложенного уведомления повторяем только текущий канал, если попытки по нему ещё не исчерпаны.
		/// Если исчерпаны — переходим к следующему каналу, всё пройденное пропускаем.
		/// </summary>
		private IReadOnlyCollection<NotificationChannelKind> BuildSkipChannels(
			IUnitOfWork unitOfWork,
			ISmsNotificationRepository notificationRepository,
			SmsNotification notification)
		{
			if(notification.Status != SmsNotificationStatus.Deferred || !notification.CurrentChannel.HasValue)
			{
				return Array.Empty<NotificationChannelKind>();
			}

			var currentChannel = notification.CurrentChannel.Value;
			var channelOrder = _channelSettings.GetChannelOrder(NotificationMessageType.Notification);

			var currentChannelIndex = -1;

			for(var index = 0; index < channelOrder.Count; index++)
			{
				if(channelOrder[index] == currentChannel)
				{
					currentChannelIndex = index;
					break;
				}
			}

			if(currentChannelIndex < 0)
			{
				return Array.Empty<NotificationChannelKind>();
			}

			var attemptsCount = notificationRepository.GetSendAttemptsCount(
				unitOfWork,
				notification.Id,
				currentChannel);

			var currentChannelExhausted = attemptsCount >= _channelSettings.MaxAttemptsPerChannel;

			var skipChannels = new List<NotificationChannelKind>(currentChannelIndex + 1);

			for(var index = 0; index <= currentChannelIndex; index++)
			{
				if(index < currentChannelIndex || currentChannelExhausted)
				{
					skipChannels.Add(channelOrder[index]);
				}
			}

			return skipChannels;
		}

		private static void SaveAttempts(
			IUnitOfWork unitOfWork,
			SmsNotification notification,
			NotificationCascadeResult result)
		{
			var attemptTime = DateTime.Now;

			foreach(var attempt in result.Attempts)
			{
				unitOfWork.Save(new NotificationSendAttempt
				{
					Notification = notification,
					ChannelKind = attempt.ChannelKind,
					Status = attempt.Status,
					ProviderMessageId = attempt.ProviderMessageId,
					ErrorDescription = attempt.ErrorDescription,
					AttemptTime = attemptTime,
					DurationMilliseconds = (int)attempt.Duration.TotalMilliseconds
				});
			}

			notification.AttemptsCount += result.Attempts.Count;
		}

		private static void ApplyResult(SmsNotification notification, NotificationCascadeResult result)
		{
			switch(result.Outcome)
			{
				case NotificationCascadeOutcome.Delivered:
					notification.Status = SmsNotificationStatus.Accepted;
					notification.CurrentChannel = result.ChannelKind;
					notification.ServerMessageId = result.ProviderMessageId;
					notification.ErrorDescription = null;
					notification.NextAttemptTime = null;
					break;

				case NotificationCascadeOutcome.Deferred:
					notification.Status = SmsNotificationStatus.Deferred;
					notification.CurrentChannel = result.ChannelKind;
					notification.ErrorDescription = result.ErrorDescription;
					notification.NextAttemptTime = result.RetryAfterUtc.HasValue
						? result.RetryAfterUtc.Value.ToLocalTime()
						: DateTime.Now.Add(_defaultRetryDelay);
					break;

				case NotificationCascadeOutcome.Expired:
					notification.Status = SmsNotificationStatus.SendExpired;
					notification.ErrorDescription = result.ErrorDescription;
					notification.NextAttemptTime = null;
					break;

				default:
					notification.Status = SmsNotificationStatus.Error;
					notification.ErrorDescription = result.ErrorDescription;
					notification.NextAttemptTime = null;
					break;
			}
		}

		protected override void OnStopService()
		{
			_smsBalanceNotifier.OnBalanceChange -= _lowBalanceNotificationService.BalanceNotifierOnBalanceChange;

			base.OnStopService();
		}
	}
}
