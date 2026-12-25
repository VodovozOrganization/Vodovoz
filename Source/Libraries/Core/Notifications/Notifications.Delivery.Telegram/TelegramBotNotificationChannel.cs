using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery.Telegram
{
	/// <summary>
	/// Канал доставки через бота Telegram.
	/// </summary>
	/// <remarks>
	/// Бот может писать только тем, кто уже начал с ним диалог, поэтому канал работает лишь для
	/// клиентов с привязкой chat_id. Документация: https://core.telegram.org/bots/api#sendmessage
	/// </remarks>
	public sealed class TelegramBotNotificationChannel : INotificationChannel
	{
		/// <summary>
		/// Ограничение Telegram на длину текста сообщения
		/// </summary>
		public const int MaxTextLength = 4096;

		private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
		{
			Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
		};

		private readonly HttpClient _httpClient;
		private readonly TelegramBotChannelOptions _options;

		public TelegramBotNotificationChannel(HttpClient httpClient, TelegramBotChannelOptions options)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.TelegramBot;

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

			var chatId = recipient?.GetMessengerAccount(Kind);

			if(string.IsNullOrWhiteSpace(chatId))
			{
				return NotificationDeliveryResult.NotApplicable("У получателя нет привязки к боту Telegram");
			}

			if(string.IsNullOrWhiteSpace(_options.BotToken))
			{
				return NotificationDeliveryResult.Failed("Не настроен токен бота Telegram");
			}

			var requestUri = string.Format(
				CultureInfo.InvariantCulture,
				"{0}/bot{1}/sendMessage",
				_options.BaseUrl.TrimEnd('/'),
				_options.BotToken);

			var payload = JsonSerializer.Serialize(
				new TelegramSendMessagePayload
				{
					ChatId = chatId,
					Text = Truncate(message.Text),
					ParseMode = string.IsNullOrWhiteSpace(_options.ParseMode) ? null : _options.ParseMode,
					ReplyMarkup = message.RequestsContact
						? TelegramReplyMarkup.CreateContactRequest()
						: null
				},
				_jsonOptions);

			using(var request = new HttpRequestMessage(HttpMethod.Post, requestUri))
			{
				request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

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
					return NotificationDeliveryResult.RetryLater($"Telegram недоступен: {ex.Message}");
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

			if(!string.IsNullOrWhiteSpace(body))
			{
				NotificationDeliveryResult parsedResult;

				if(TryParseBody(body, out parsedResult))
				{
					return parsedResult;
				}
			}

			var description = string.Format(
				CultureInfo.InvariantCulture,
				"Telegram вернул {0} ({1}): {2}",
				(int)response.StatusCode,
				response.StatusCode,
				string.IsNullOrWhiteSpace(body) ? "тело ответа пустое" : body);

			return (int)response.StatusCode >= 500
				? NotificationDeliveryResult.RetryLater(description)
				: NotificationDeliveryResult.Failed(description);
		}

		private static bool TryParseBody(string body, out NotificationDeliveryResult result)
		{
			result = null;

			try
			{
				using(var document = JsonDocument.Parse(body))
				{
					var root = document.RootElement;

					// Ответ Telegram всегда содержит поле ok. Если его нет, тело не распознано —
					// решение принимаем по HTTP-статусу, а не считаем сообщение отправленным
					if(!root.TryGetProperty("ok", out var okElement))
					{
						return false;
					}

					var isOk = okElement.ValueKind != JsonValueKind.False;

					if(isOk)
					{
						result = root.TryGetProperty("result", out var resultElement)
							&& resultElement.TryGetProperty("message_id", out var messageIdElement)
								? NotificationDeliveryResult.Sent(messageIdElement.ToString())
								: NotificationDeliveryResult.Sent();

						return true;
					}

					var errorCode = root.TryGetProperty("error_code", out var errorCodeElement)
						&& errorCodeElement.TryGetInt32(out var parsedCode)
							? parsedCode
							: (int?)null;

					var errorMessage = root.TryGetProperty("description", out var descriptionElement)
						? descriptionElement.GetString()
						: null;

					var description = string.Format(
						CultureInfo.InvariantCulture,
						"Telegram вернул ошибку {0}: {1}",
						errorCode?.ToString(CultureInfo.InvariantCulture) ?? "без кода",
						errorMessage);

					if(errorCode == 429)
					{
						result = NotificationDeliveryResult.RetryLater(description, GetRetryAfter(root));
					}
					else if(errorCode == 403)
					{
						// Бот заблокирован пользователем или удалён из чата
						result = NotificationDeliveryResult.Failed(description, recipientUnavailable: true);
					}
					else if(errorCode == 400)
					{
						var recipientUnavailable = errorMessage != null
							&& (errorMessage.IndexOf("chat not found", StringComparison.OrdinalIgnoreCase) >= 0
								|| errorMessage.IndexOf("user is deactivated", StringComparison.OrdinalIgnoreCase) >= 0);

						result = NotificationDeliveryResult.Failed(description, recipientUnavailable);
					}
					else
					{
						result = NotificationDeliveryResult.RetryLater(description);
					}

					return true;
				}
			}
			catch(JsonException)
			{
				return false;
			}
		}

		private static DateTime? GetRetryAfter(JsonElement root)
		{
			if(root.TryGetProperty("parameters", out var parameters)
				&& parameters.TryGetProperty("retry_after", out var retryAfter)
				&& retryAfter.TryGetInt32(out var seconds)
				&& seconds > 0)
			{
				return DateTime.UtcNow.AddSeconds(seconds);
			}

			return null;
		}

		private static string Truncate(string text) =>
			string.IsNullOrEmpty(text) || text.Length <= MaxTextLength
				? text
				: text.Substring(0, MaxTextLength);

		private sealed class TelegramSendMessagePayload
		{
			[JsonPropertyName("chat_id")]
			public string ChatId { get; set; }

			[JsonPropertyName("text")]
			public string Text { get; set; }

			[JsonPropertyName("parse_mode")]
			[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
			public string ParseMode { get; set; }

			[JsonPropertyName("reply_markup")]
			[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
			public TelegramReplyMarkup ReplyMarkup { get; set; }
		}

		private sealed class TelegramReplyMarkup
		{
			[JsonPropertyName("keyboard")]
			public TelegramKeyboardButton[][] Keyboard { get; set; }

			[JsonPropertyName("resize_keyboard")]
			public bool ResizeKeyboard { get; set; }

			[JsonPropertyName("one_time_keyboard")]
			public bool OneTimeKeyboard { get; set; }

			public static TelegramReplyMarkup CreateContactRequest() =>
				new TelegramReplyMarkup
				{
					Keyboard = new[]
					{
						new[]
						{
							new TelegramKeyboardButton
							{
								Text = "Поделиться номером",
								RequestContact = true
							}
						}
					},
					ResizeKeyboard = true,
					OneTimeKeyboard = true
				};
		}

		private sealed class TelegramKeyboardButton
		{
			[JsonPropertyName("text")]
			public string Text { get; set; }

			[JsonPropertyName("request_contact")]
			public bool RequestContact { get; set; }
		}
	}
}
