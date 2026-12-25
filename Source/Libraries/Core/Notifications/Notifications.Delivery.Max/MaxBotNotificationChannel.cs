using System;
using System.Collections.Generic;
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

namespace Notifications.Delivery.Max
{
	/// <summary>
	/// Канал доставки через бота MAX.
	/// </summary>
	/// <remarks>
	/// MAX не умеет отправлять сообщения по номеру телефона: получатель задаётся только user_id,
	/// поэтому канал работает лишь для клиентов, которые уже начали диалог с ботом.
	/// Документация: https://dev.max.ru/docs-api/methods/POST/messages/
	/// </remarks>
	public sealed class MaxBotNotificationChannel : INotificationChannel
	{
		/// <summary>
		/// Ограничение MAX на длину текста сообщения
		/// </summary>
		public const int MaxTextLength = 4000;

		private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		};

		private readonly HttpClient _httpClient;
		private readonly MaxBotChannelOptions _options;

		public MaxBotNotificationChannel(HttpClient httpClient, MaxBotChannelOptions options)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.MaxBot;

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

			var userId = recipient?.GetMessengerAccount(Kind);

			if(string.IsNullOrWhiteSpace(userId))
			{
				return NotificationDeliveryResult.NotApplicable("У получателя нет привязки к боту MAX");
			}

			if(string.IsNullOrWhiteSpace(_options.AccessToken))
			{
				return NotificationDeliveryResult.Failed("Не настроен токен бота MAX");
			}

			var requestUri = $"{_options.BaseUrl.TrimEnd('/')}/messages?user_id={Uri.EscapeDataString(userId)}";

			var payload = JsonSerializer.Serialize(
				new MaxSendMessagePayload
				{
					Text = Truncate(message.Text),
					Format = "markdown",
					Attachments = message.RequestsContact
						? new List<MaxAttachment>
						{
							MaxAttachment.CreateContactRequest()
						}
						: null
				},
				_jsonOptions);

			using(var request = new HttpRequestMessage(HttpMethod.Post, requestUri))
			{
				request.Headers.TryAddWithoutValidation("Authorization", _options.AccessToken);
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
					var innerMessage = ex.InnerException?.Message;

					return NotificationDeliveryResult.RetryLater(
						string.IsNullOrWhiteSpace(innerMessage)
							? $"MAX недоступен: {ex.Message}"
							: $"MAX недоступен: {ex.Message} ({innerMessage})");
				}

				using(response)
				{
					return await ParseResponseAsync(response, cancellationToken).ConfigureAwait(false);
				}
			}
		}

		private static async Task<NotificationDeliveryResult> ParseResponseAsync(
			HttpResponseMessage response,
			CancellationToken cancellationToken)
		{
			if(response.IsSuccessStatusCode)
			{
				var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

				return ParseSuccessBody(body);
			}

			var errorBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
			var errorDescription = BuildErrorDescription(response.StatusCode, errorBody);

			switch(response.StatusCode)
			{
				case HttpStatusCode.Unauthorized:
				case HttpStatusCode.NotFound:
				case HttpStatusCode.BadRequest:
					return NotificationDeliveryResult.Failed(errorDescription);

				case HttpStatusCode.Forbidden:
					// Бот заблокирован пользователем или у бота нет доступа к диалогу
					return NotificationDeliveryResult.Failed(errorDescription, recipientUnavailable: true);

				case (HttpStatusCode)429:
					return NotificationDeliveryResult.RetryLater(errorDescription, GetRetryAfter(response));

				case HttpStatusCode.ServiceUnavailable:
				case HttpStatusCode.InternalServerError:
					return NotificationDeliveryResult.RetryLater(errorDescription);

				default:
					return (int)response.StatusCode >= 500
						? NotificationDeliveryResult.RetryLater(errorDescription)
						: NotificationDeliveryResult.Failed(errorDescription);
			}
		}

		private static NotificationDeliveryResult ParseSuccessBody(string body)
		{
			if(string.IsNullOrWhiteSpace(body))
			{
				return NotificationDeliveryResult.Sent();
			}

			try
			{
				using(var document = JsonDocument.Parse(body))
				{
					var root = document.RootElement;

					if(root.TryGetProperty("success", out var success)
						&& success.ValueKind == JsonValueKind.False)
					{
						var errorCode = root.TryGetProperty("code", out var code) ? code.ToString() : null;
						var errorMessage = root.TryGetProperty("message", out var description) ? description.GetString() : null;
						var recipientUnavailable = errorCode != null
							&& errorCode.IndexOf("chat.denied", StringComparison.OrdinalIgnoreCase) >= 0;

						return NotificationDeliveryResult.Failed(
							$"MAX вернул ошибку {errorCode}: {errorMessage}",
							recipientUnavailable);
					}

					if(root.TryGetProperty("message", out var messageElement)
						&& messageElement.TryGetProperty("body", out var bodyElement)
						&& bodyElement.TryGetProperty("mid", out var midElement))
					{
						return NotificationDeliveryResult.Sent(midElement.GetString());
					}

					return NotificationDeliveryResult.Sent();
				}
			}
			catch(JsonException ex)
			{
				return NotificationDeliveryResult.Failed($"Некорректный ответ MAX: {ex.Message}");
			}
		}

		private static DateTime? GetRetryAfter(HttpResponseMessage response)
		{
			if(response.Headers.RetryAfter?.Delta is TimeSpan delta)
			{
				return DateTime.UtcNow.Add(delta);
			}

			if(response.Headers.RetryAfter?.Date is DateTimeOffset date)
			{
				return date.UtcDateTime;
			}

			return null;
		}

		private static string BuildErrorDescription(HttpStatusCode statusCode, string body) =>
			string.Format(
				CultureInfo.InvariantCulture,
				"MAX вернул {0} ({1}): {2}",
				(int)statusCode,
				statusCode,
				string.IsNullOrWhiteSpace(body) ? "тело ответа пустое" : body);

		private static string Truncate(string text) =>
			string.IsNullOrEmpty(text) || text.Length <= MaxTextLength
				? text
				: text.Substring(0, MaxTextLength);

		private sealed class MaxSendMessagePayload
		{
			public string Text { get; set; }

			public string Format { get; set; }

			public List<MaxAttachment> Attachments { get; set; }
		}

		private sealed class MaxAttachment
		{
			public string Type { get; set; }

			public MaxInlineKeyboardPayload Payload { get; set; }

			public static MaxAttachment CreateContactRequest() =>
				new MaxAttachment
				{
					Type = "inline_keyboard",
					Payload = new MaxInlineKeyboardPayload
					{
						Buttons = new[]
						{
							new[]
							{
								new MaxKeyboardButton
								{
									Type = "request_contact",
									Text = "Поделиться номером"
								}
							}
						}
					}
				};
		}

		private sealed class MaxInlineKeyboardPayload
		{
			public MaxKeyboardButton[][] Buttons { get; set; }
		}

		private sealed class MaxKeyboardButton
		{
			public string Type { get; set; }

			public string Text { get; set; }
		}
	}
}
