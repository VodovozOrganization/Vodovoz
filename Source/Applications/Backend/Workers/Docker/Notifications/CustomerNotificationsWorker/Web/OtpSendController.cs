using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Notifications;
using Vodovoz.EntityRepositories.Notifications;
using Vodovoz.Services.Notifications;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Синхронная отправка кода подтверждения через каскад каналов.
	/// Вызывается сервисом OTP; возвращает канал, статус и идентификатор запроса у провайдера.
	/// </summary>
	[ApiController]
	[Route("api/otp")]
	public class OtpSendController : ControllerBase
	{
		private readonly INotificationCascade _notificationCascade;
		private readonly IMessengerAccountRepository _messengerAccountRepository;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IOtpSendGuard _otpSendGuard;
		private readonly ILogger<OtpSendController> _logger;
		private readonly OtpApiOptions _options;

		public OtpSendController(
			INotificationCascade notificationCascade,
			IMessengerAccountRepository messengerAccountRepository,
			IUnitOfWorkFactory unitOfWorkFactory,
			IOtpSendGuard otpSendGuard,
			ILogger<OtpSendController> logger,
			IOptions<OtpApiOptions> options)
		{
			_notificationCascade = notificationCascade
				?? throw new ArgumentNullException(nameof(notificationCascade));
			_messengerAccountRepository = messengerAccountRepository
				?? throw new ArgumentNullException(nameof(messengerAccountRepository));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_otpSendGuard = otpSendGuard ?? throw new ArgumentNullException(nameof(otpSendGuard));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
		}

		[HttpPost("send")]
		public async Task<ActionResult<OtpSendResponse>> Send(
			[FromBody] OtpSendRequest request,
			CancellationToken cancellationToken)
		{
			if(!IsAuthorized())
			{
				return Unauthorized();
			}

			if(request is null || string.IsNullOrWhiteSpace(request.Text))
			{
				return BadRequest(new OtpSendResponse
				{
					ErrorDescription = "Не заполнен текст сообщения"
				});
			}

			if(!TryGetMessageType(request.ClientType, out var messageType))
			{
				return BadRequest(new OtpSendResponse
				{
					ErrorDescription = "Неизвестный тип клиента. Ожидается Physical или Legal"
				});
			}

			if(!string.IsNullOrWhiteSpace(request.RequestId)
				&& _otpSendGuard.TryGetIdempotentResponse(request.RequestId, out var cachedResponse))
			{
				return Ok(cachedResponse);
			}

			var recipientKey = BuildRecipientKey(request);

			if(_otpSendGuard.IsRateLimitExceeded(recipientKey))
			{
				_logger.LogWarning("OTP: превышен лимит запросов кодов для получателя {RecipientKey}", recipientKey);

				return StatusCode(429, new OtpSendResponse
				{
					ErrorDescription = "Превышен лимит запросов кодов для получателя"
				});
			}

			using var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot(nameof(OtpSendController));

			var messengerAccounts = string.IsNullOrWhiteSpace(request.Phone)
				? null
				: _messengerAccountRepository.GetActiveAccountsByPhone(unitOfWork, request.Phone);

			var phoneRegisteredInMessengerAccounts = !string.IsNullOrWhiteSpace(request.Phone)
				&& _messengerAccountRepository.HasAccountsByPhone(unitOfWork, request.Phone);

			var recipient = new NotificationRecipient(
				request.Phone,
				messengerAccounts: messengerAccounts,
				email: request.Email,
				phoneRegisteredInMessengerAccounts: phoneRegisteredInMessengerAccounts);

			var message = new NotificationDeliveryMessage(
				0,
				request.Text,
				expiredTime: request.ExpiredTime,
				messageType: messageType);

			var result = await _notificationCascade.DeliverAsync(message, recipient, cancellationToken);

			foreach(var attempt in result.Attempts)
			{
				unitOfWork.Save(new NotificationSendAttempt
				{
					ChannelKind = attempt.ChannelKind,
					Status = attempt.Status,
					ProviderMessageId = attempt.ProviderMessageId,
					ErrorDescription = attempt.ErrorDescription,
					AttemptTime = DateTime.Now,
					DurationMilliseconds = (int)attempt.Duration.TotalMilliseconds
				});
			}

			unitOfWork.Commit();

			_logger.LogInformation(
				"OTP: отправка кода завершилась результатом {Outcome}, канал {Channel}",
				result.Outcome,
				result.ChannelKind);

			var sendResponse = new OtpSendResponse
			{
				IsDelivered = result.IsDelivered,
				Outcome = result.Outcome.ToString(),
				Channel = result.ChannelKind?.ToString(),
				ProviderMessageId = result.ProviderMessageId,
				ErrorDescription = result.ErrorDescription
			};

			_otpSendGuard.SaveIdempotentResponse(request.RequestId, sendResponse);

			return Ok(sendResponse);
		}

		private static string BuildRecipientKey(OtpSendRequest request)
		{
			if(!string.IsNullOrWhiteSpace(request.Phone))
			{
				return PhoneNumberNormalizer.Normalize(request.Phone) ?? request.Phone.Trim();
			}

			return request.Email?.Trim().ToLowerInvariant();
		}

		private bool IsAuthorized()
		{
			if(string.IsNullOrWhiteSpace(_options.ApiKey))
			{
				return true;
			}

			return Request.Headers.TryGetValue("X-Api-Key", out var headerValue)
				&& headerValue.ToString() == _options.ApiKey;
		}

		private static bool TryGetMessageType(string clientType, out NotificationMessageType messageType)
		{
			if(string.IsNullOrWhiteSpace(clientType)
				|| clientType.Equals("Physical", StringComparison.OrdinalIgnoreCase))
			{
				messageType = NotificationMessageType.OtpPhysical;

				return true;
			}

			if(clientType.Equals("Legal", StringComparison.OrdinalIgnoreCase))
			{
				messageType = NotificationMessageType.OtpLegal;

				return true;
			}

			messageType = NotificationMessageType.OtpPhysical;

			return false;
		}
	}
}
