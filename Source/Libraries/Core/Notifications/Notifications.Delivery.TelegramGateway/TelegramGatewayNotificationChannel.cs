using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Contracts.Requests;
using Telegram.Contracts.Response;
using Telegram.GatewayApi.Client;

namespace Notifications.Delivery.TelegramGateway
{
	/// <summary>
	/// Канал доставки кодов подтверждения через Telegram Gateway.
	/// </summary>
	/// <remarks>
	/// Сервис платный, отправляет только верификационные сообщения по номеру телефона.
	/// Если сообщение содержит числовой код длиной 4–8 цифр, он передаётся как есть,
	/// иначе Telegram генерирует код сам. Возвращённый request_id нужен для проверки кода.
	/// </remarks>
	public sealed class TelegramGatewayNotificationChannel : INotificationChannel
	{
		private readonly ITelegramGatewayApiClient _gatewayApiClient;
		private readonly TelegramGatewayChannelOptions _options;

		public TelegramGatewayNotificationChannel(
			ITelegramGatewayApiClient gatewayApiClient,
			TelegramGatewayChannelOptions options)
		{
			_gatewayApiClient = gatewayApiClient ?? throw new ArgumentNullException(nameof(gatewayApiClient));
			_options = options ?? throw new ArgumentNullException(nameof(options));

			if(_options.CodeLength < 4 || _options.CodeLength > 8)
			{
				throw new ArgumentOutOfRangeException(
					nameof(options),
					"Длина кода Telegram Gateway должна быть от 4 до 8 символов");
			}

			if(_options.TtlSeconds < 30 || _options.TtlSeconds > 3600)
			{
				throw new ArgumentOutOfRangeException(
					nameof(options),
					"Время жизни кода Telegram Gateway должно быть от 30 до 3600 секунд");
			}
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.TelegramGateway;

		/// <inheritdoc/>
		public bool CanDeliver(NotificationRecipient recipient) =>
			recipient != null && recipient.HasPhoneNumber;

		/// <inheritdoc/>
		public async Task<NotificationDeliveryResult> SendAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default)
		{
			if(message is null)
			{
				throw new ArgumentNullException(nameof(message));
			}

			if(!CanDeliver(recipient))
			{
				return NotificationDeliveryResult.NotApplicable("У получателя не заполнен номер телефона");
			}

			var phoneNumber = ToE164(recipient.PhoneNumber);

			if(phoneNumber is null)
			{
				return NotificationDeliveryResult.Failed("Номер телефона не подходит для Telegram Gateway");
			}

			cancellationToken.ThrowIfCancellationRequested();

			ResponseDto checkResponse;

			try
			{
				checkResponse = await _gatewayApiClient
					.CheckSendAbility(CheckSendAbilityRequest.Create(phoneNumber))
					.ConfigureAwait(false);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				return NotificationDeliveryResult.RetryLater($"Telegram Gateway недоступен: {ex.Message}");
			}

			if(checkResponse is null)
			{
				return NotificationDeliveryResult.RetryLater("Telegram Gateway не вернул ответ на проверку возможности отправки");
			}

			if(!checkResponse.Ok)
			{
				return NotificationDeliveryResult.Failed($"Telegram Gateway не может отправить код: {checkResponse.Error}");
			}

			var requestId = checkResponse.Result?.RequestId;

			if(string.IsNullOrWhiteSpace(requestId))
			{
				return NotificationDeliveryResult.NotApplicable("Получатель не может принять код через Telegram Gateway");
			}

			var sendRequest = IsVerificationCode(message.Text)
				? SendVerificationMessageRequest.Create(
					phoneNumber,
					requestId,
					code: message.Text,
					ttl: _options.TtlSeconds)
				: SendVerificationMessageRequest.Create(
					phoneNumber,
					requestId,
					codeLength: _options.CodeLength,
					ttl: _options.TtlSeconds);

			ResponseDto sendResponse;

			try
			{
				sendResponse = await _gatewayApiClient
					.SendVerificationMessage(sendRequest)
					.ConfigureAwait(false);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				return NotificationDeliveryResult.RetryLater($"Telegram Gateway недоступен: {ex.Message}");
			}

			if(sendResponse is null)
			{
				return NotificationDeliveryResult.RetryLater("Telegram Gateway не вернул ответ на отправку кода");
			}

			if(!sendResponse.Ok)
			{
				return NotificationDeliveryResult.Failed($"Telegram Gateway не отправил код: {sendResponse.Error}");
			}

			var sentRequestId = sendResponse.Result?.RequestId;

			return string.IsNullOrWhiteSpace(sentRequestId)
				? NotificationDeliveryResult.Sent()
				: NotificationDeliveryResult.Sent(sentRequestId);
		}

		private static bool IsVerificationCode(string text) =>
			!string.IsNullOrWhiteSpace(text)
			&& text.Length >= 4
			&& text.Length <= 8
			&& text.All(char.IsDigit);

		private static string ToE164(string phoneNumber)
		{
			var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());

			if(digits.Length == 10)
			{
				return "+7" + digits;
			}

			if(digits.Length == 11 && (digits[0] == '7' || digits[0] == '8'))
			{
				return "+7" + digits.Substring(1);
			}

			return null;
		}
	}
}
