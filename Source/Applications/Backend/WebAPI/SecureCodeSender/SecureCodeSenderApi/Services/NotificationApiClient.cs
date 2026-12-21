using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecureCodeSenderApi.Configs;

namespace SecureCodeSenderApi.Services
{
	/// <summary>
	/// Отправка кодов через HTTP API сервиса уведомлений
	/// </summary>
	public class NotificationApiClient : INotificationApiClient
	{
		private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true,
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase
		};

		private readonly HttpClient _httpClient;
		private readonly ILogger<NotificationApiClient> _logger;
		private readonly NotificationApiOptions _options;

		public NotificationApiClient(
			HttpClient httpClient,
			IOptions<NotificationApiOptions> options,
			ILogger<NotificationApiClient> logger)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
		}

		/// <inheritdoc/>
		public async Task<NotificationApiSendResponse> SendOtpAsync(
			NotificationApiSendRequest request,
			CancellationToken cancellationToken = default)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			if(string.IsNullOrWhiteSpace(_options.BaseUrl))
			{
				return new NotificationApiSendResponse
				{
					ErrorDescription = "Не настроен адрес сервиса уведомлений"
				};
			}

			try
			{
				using var response = await _httpClient
					.PostAsJsonAsync("api/otp/send", request, _jsonOptions, cancellationToken)
					.ConfigureAwait(false);

				var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

				if(!response.IsSuccessStatusCode)
				{
					_logger.LogWarning(
						"Сервис уведомлений вернул {StatusCode} при отправке кода: {Body}",
						(int)response.StatusCode,
						body);

					return new NotificationApiSendResponse
					{
						ErrorDescription = $"Сервис уведомлений вернул {(int)response.StatusCode}: {body}"
					};
				}

				return JsonSerializer.Deserialize<NotificationApiSendResponse>(body, _jsonOptions)
					?? new NotificationApiSendResponse
					{
						ErrorDescription = "Сервис уведомлений вернул пустой ответ"
					};
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка обращения к сервису уведомлений");

				return new NotificationApiSendResponse
				{
					ErrorDescription = $"Сервис уведомлений недоступен: {ex.Message}"
				};
			}
		}
	}
}
