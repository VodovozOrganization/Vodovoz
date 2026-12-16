using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery.Vk
{
	/// <summary>
	/// Канал доставки через сообщество ВКонтакте.
	/// </summary>
	/// <remarks>
	/// VK не умеет отправлять сообщения по номеру телефона: получатель задаётся только peer_id,
	/// поэтому канал работает лишь для клиентов, которые уже разрешили сообщения от сообщества.
	/// Документация: https://dev.vk.ru/ru/method/messages.send
	/// </remarks>
	public sealed class VkBotNotificationChannel : INotificationChannel
	{
		/// <summary>
		/// Ограничение VK на длину текста сообщения
		/// </summary>
		public const int MaxTextLength = 9000;

		/// <summary>
		/// Ошибки VK, при которых имеет смысл повторить отправку позже:
		/// слишком много запросов в секунду, слишком много однотипных действий, внутренняя ошибка сервера,
		/// капча, превышен лимит на вызов метода
		/// </summary>
		private static readonly HashSet<int> _temporaryErrorCodes = new HashSet<int> { 6, 9, 10, 14, 29 };

		/// <summary>
		/// Ошибки VK, при которых получатель недоступен навсегда:
		/// в чёрном списке, нет разрешения на сообщения, приватность, контакт не найден
		/// </summary>
		private static readonly HashSet<int> _recipientUnavailableErrorCodes = new HashSet<int> { 900, 901, 902, 936 };

		private readonly HttpClient _httpClient;
		private readonly VkBotChannelOptions _options;

		public VkBotNotificationChannel(HttpClient httpClient, VkBotChannelOptions options)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.VkBot;

		/// <inheritdoc/>
		public bool CanDeliver(NotificationRecipient recipient) =>
			recipient != null && recipient.HasMessengerAccount(Kind);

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

			var peerId = recipient?.GetMessengerAccount(Kind);

			if(string.IsNullOrWhiteSpace(peerId))
			{
				return NotificationDeliveryResult.NotApplicable("У получателя нет привязки к сообществу ВКонтакте");
			}

			if(string.IsNullOrWhiteSpace(_options.AccessToken))
			{
				return NotificationDeliveryResult.Failed("Не настроен ключ доступа сообщества ВКонтакте");
			}

			var requestUri = string.Format(
				CultureInfo.InvariantCulture,
				"{0}/messages.send?v={1}",
				_options.BaseUrl.TrimEnd('/'),
				_options.ApiVersion);

			var form = new Dictionary<string, string>
			{
				{ "access_token", _options.AccessToken },
				{ "peer_id", peerId },
				{ "message", Truncate(message.Text) },
				{ "random_id", GenerateRandomId() }
			};

			using(var request = new HttpRequestMessage(HttpMethod.Post, requestUri))
			{
				request.Content = new FormUrlEncodedContent(form);

				HttpResponseMessage response;

				try
				{
					response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
				}
				catch(OperationCanceledException)
				{
					throw;
				}
				catch(HttpRequestException ex)
				{
					return NotificationDeliveryResult.RetryLater($"ВКонтакте недоступен: {ex.Message}");
				}

				using(response)
				{
					return await ParseResponseAsync(response).ConfigureAwait(false);
				}
			}
		}

		private static async Task<NotificationDeliveryResult> ParseResponseAsync(HttpResponseMessage response)
		{
			var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

			if(!response.IsSuccessStatusCode)
			{
				var description = string.Format(
					CultureInfo.InvariantCulture,
					"ВКонтакте вернул {0} ({1}): {2}",
					(int)response.StatusCode,
					response.StatusCode,
					string.IsNullOrWhiteSpace(body) ? "тело ответа пустое" : body);

				return NotificationDeliveryResult.RetryLater(description);
			}

			if(string.IsNullOrWhiteSpace(body))
			{
				return NotificationDeliveryResult.RetryLater("ВКонтакте вернул пустой ответ");
			}

			try
			{
				using(var document = JsonDocument.Parse(body))
				{
					var root = document.RootElement;

					if(root.TryGetProperty("error", out var error))
					{
						return BuildErrorResult(error);
					}

					if(root.TryGetProperty("response", out var responseElement))
					{
						return NotificationDeliveryResult.Sent(responseElement.ToString());
					}

					return NotificationDeliveryResult.RetryLater("Неизвестный ответ ВКонтакте");
				}
			}
			catch(JsonException ex)
			{
				return NotificationDeliveryResult.RetryLater($"Некорректный ответ ВКонтакте: {ex.Message}");
			}
		}

		private static NotificationDeliveryResult BuildErrorResult(JsonElement error)
		{
			var errorCode = error.TryGetProperty("error_code", out var codeElement)
				&& codeElement.TryGetInt32(out var parsedCode)
					? parsedCode
					: (int?)null;

			var errorMessage = error.TryGetProperty("error_msg", out var messageElement)
				? messageElement.GetString()
				: null;

			var description = string.Format(
				CultureInfo.InvariantCulture,
				"ВКонтакте вернул ошибку {0}: {1}",
				errorCode?.ToString(CultureInfo.InvariantCulture) ?? "без кода",
				errorMessage);

			if(errorCode.HasValue && _temporaryErrorCodes.Contains(errorCode.Value))
			{
				return NotificationDeliveryResult.RetryLater(description);
			}

			var recipientUnavailable = errorCode.HasValue
				&& _recipientUnavailableErrorCodes.Contains(errorCode.Value);

			return NotificationDeliveryResult.Failed(description, recipientUnavailable);
		}

		/// <summary>
		/// Уникальный идентификатор сообщения в диалоге: VK проверяет уникальность random_id в пределах часа
		/// </summary>
		private static string GenerateRandomId()
		{
			var bytes = Guid.NewGuid().ToByteArray();
			var value = BitConverter.ToInt32(bytes, 0) & int.MaxValue;

			return value.ToString(CultureInfo.InvariantCulture);
		}

		private static string Truncate(string text) =>
			string.IsNullOrEmpty(text) || text.Length <= MaxTextLength
				? text
				: text.Substring(0, MaxTextLength);
	}
}
