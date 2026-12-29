using CloudPaymentsApi.Library.Models;
using CloudPaymentsApi.Library.Requests;
using CloudPaymentsApi.Library.Responses;
using Microsoft.Extensions.Logging;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CloudPaymentsApi.Library.Configs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace CloudPaymentsApi.Client
{
	/// <summary>
	/// API клиент для интеграции с CloudPayments
	/// </summary>
	public class CloudPaymentsApiClient : ICloudPaymentsApiClient
	{
		private readonly HttpClient _httpClient;
		private readonly ILogger<CloudPaymentsApiClient> _logger;
		private readonly IOptionsSnapshot<CloudPaymentsOptions> _cloudPaymentsOptions;
		private readonly JsonSerializerOptions _jsonOptions;

		public CloudPaymentsApiClient(
			HttpClient httpClient,
			ILogger<CloudPaymentsApiClient> logger,
			IOptionsSnapshot<CloudPaymentsOptions> cloudPaymentsOptions,
			JsonSerializerOptions jsonOptions)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_cloudPaymentsOptions = cloudPaymentsOptions ?? throw new ArgumentNullException(nameof(cloudPaymentsOptions));
			_jsonOptions = jsonOptions ?? throw new ArgumentNullException(nameof(jsonOptions));
		}

		public async Task<CloudPaymentsResponse<CloudPaymentsTransaction>> GetTransactionAsync(
			long transactionId,
			CancellationToken cancellationToken)
		{
			try
			{
				_logger.LogDebug("Запрос информации о транзакции {TransactionId}", transactionId);

				var request = new { TransactionId = transactionId };
				var response = await PostAsync<CloudPaymentsTransaction>("payments/get", request, cancellationToken);

				if(response?.Success is true)
				{
					_logger.LogDebug("Транзакция {TransactionId} получена успешно, статус: {Status}",
						transactionId, response.Model?.Status);
				}
				else
				{
					_logger.LogWarning("Не удалось получить транзакцию {TransactionId}: {Message}",
						transactionId, response?.Message);
				}

				return response;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при получении транзакции {TransactionId}", transactionId);
				throw;
			}
		}

		public async Task<CloudPaymentsResponse<CloudPaymentsRefundResult>> RefundAsync(
			CloudPaymentsRefundRequest request,
			string idempotenceKey,
			CancellationToken cancellationToken)
		{
			try
			{
				_logger.LogInformation("Выполнение возврата для транзакции {TransactionId}, сумма: {Amount}",
					request.TransactionId, request.Amount);

				var response = await PostAsync<CloudPaymentsRefundResult>("payments/refund", request, cancellationToken, idempotenceKey);

				if(response?.Success is true)
				{
					_logger.LogInformation("Возврат успешно создан, ID транзакции возврата: {RefundTransactionId}",
						response.Model?.TransactionId);
				}
				else
				{
					_logger.LogWarning("Не удалось выполнить возврат для {TransactionId}: {Message} (ErrorCode: {ErrorCode})",
						request.TransactionId, response?.Message, response?.ErrorCode);
				}

				return response;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при выполнении возврата для транзакции {TransactionId}",
					request.TransactionId);
				throw new InvalidOperationException($"Не удалось выполнить возврат по транзакции {request.TransactionId}", ex);
			}
		}

		public async Task<CloudPaymentsResponse<CloudPaymentsTokenChargeResult>> ChargeByTokenAsync(
			CloudPaymentsTokenChargeRequest request,
			string requestId,
			string publicId,
			CancellationToken cancellationToken)
		{
			_logger.LogInformation(
				"Выполнение списания по токену: " +
				"InvoiceId={InvoiceId}, Amount={Amount} {Currency}, AccountId={AccountId}, TokenTail=****{TokenTail}, RequestId={RequestId}",
				request.InvoiceId,
				request.Amount,
				request.Currency,
				request.AccountId,
				MaskToken(request.Token),
				requestId);

			var response = await PostAsync<CloudPaymentsTokenChargeResult>(
				"payments/tokens/charge", request, cancellationToken, requestId, publicId);

			if(response?.Success is true)
			{
				_logger.LogInformation(
					"Списание по токену выполнено: InvoiceId={InvoiceId}, TransactionId={TransactionId}, Status={Status}",
					request.InvoiceId,
					response.Model?.TransactionId,
					response.Model?.Status);
			}
			else
			{
				_logger.LogWarning(
					"Не удалось выполнить списание по токену: InvoiceId={InvoiceId}, Message={Message}, ErrorCode={ErrorCode}",
					request.InvoiceId,
					response?.Message,
					response?.ErrorCode);
			}

			return response;
		}

		public async Task<CloudPaymentsResponse<CloudPaymentsTransaction>> FindPaymentAsync(
			CloudPaymentsFindPaymentRequest request,
			string requestId,
			string publicId,
			CancellationToken cancellationToken)
		{
			_logger.LogInformation(
				"Поиск платежа: InvoiceId={InvoiceId}, AccountId={AccountId}, From={From}, To={To}, RequestId={RequestId}",
				request.InvoiceId,
				request.AccountId,
				request.From,
				request.To,
				requestId);

			var response = await PostAsync<CloudPaymentsTransaction>(
				"v2/payments/find", request, cancellationToken, requestId, publicId);

			if(response?.Success is true)
			{
				_logger.LogInformation(
					"Платёж найден: InvoiceId={InvoiceId}, TransactionId={TransactionId}, Status={Status}",
					request.InvoiceId,
					response.Model?.TransactionId,
					response.Model?.Status);
			}
			else
			{
				_logger.LogWarning(
					"Не удалось найти платёж: InvoiceId={InvoiceId}, Message={Message}",
					request.InvoiceId,
					response?.Message);
			}

			return response;
		}

		/// <summary>
		/// Маскирует токен карты для безопасного логирования: оставляет только последние 4 символа
		/// </summary>
		private static string MaskToken(string token)
		{
			if(string.IsNullOrEmpty(token))
			{
				return string.Empty;
			}

			var tailLength = Math.Min(4, token.Length);
			var tail = token.Substring(token.Length - tailLength);
			return new string('*', token.Length - tailLength) + tail;
		}

		/// <summary>
		/// Общий метод для POST запросов к API CloudPayments
		/// </summary>
		private async Task<CloudPaymentsResponse<T>> PostAsync<T>(
			string endpoint,
			object data,
			CancellationToken cancellationToken,
			string idempotenceKey = null,
			string publicId = null)
		{
			try
			{
				Prepare(publicId);
				
				var json = JsonSerializer.Serialize(data, _jsonOptions);
				_logger.LogDebug("Отправка запроса на {Endpoint}", endpoint);

				using var content = new StringContent(json, Encoding.UTF8, "application/json");

				if(!string.IsNullOrEmpty(idempotenceKey))
				{
					content.Headers.Add("X-Request-ID", idempotenceKey);
				}

				using var response = await _httpClient.PostAsync(endpoint, content, cancellationToken);

				var responseJson = await response.Content.ReadAsStringAsync();
				_logger.LogInformation("Ответ от {Endpoint}: {StatusCode} - {Response}",
					endpoint, response.StatusCode, responseJson);

				if(!response.IsSuccessStatusCode)
				{
					_logger.LogWarning("HTTP ошибка при вызове {Endpoint}: {StatusCode}",
						endpoint, response.StatusCode);

					var errorResponse = JsonSerializer.Deserialize<CloudPaymentsResponse<T>>(responseJson);
					if(errorResponse is not null)
					{
						return errorResponse;
					}

					return new CloudPaymentsResponse<T>
					{
						Success = false,
						Message = $"HTTP {response.StatusCode}: {responseJson}",
						ErrorCode = response.StatusCode.ToString()
					};
				}

				var result = JsonSerializer.Deserialize<CloudPaymentsResponse<T>>(responseJson, _jsonOptions);
				return result;
			}
			catch(HttpRequestException ex)
			{
				_logger.LogError(ex, "Ошибка HTTP запроса к {Endpoint}", endpoint);
				throw new Exception($"Ошибка соединения с CloudPayments: {ex.Message}", ex);
			}
			catch(JsonException ex)
			{
				_logger.LogError(ex, "Ошибка десериализации ответа от {Endpoint}", endpoint);
				throw new Exception($"Ошибка формата ответа от CloudPayments: {ex.Message}", ex);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Неожиданная ошибка при запросе к {Endpoint}", endpoint);
				throw new Exception($"Неожиданная ошибка при обращении к CloudPayments: {ex.Message}", ex);
			}
		}

		private void Prepare(string publicId = null)
		{
			var options = _cloudPaymentsOptions.Value;
			publicId ??= options.PublicId;
			
			_httpClient.BaseAddress = new Uri(options.ApiUrl);

			var authToken = Convert.ToBase64String(
				Encoding.ASCII.GetBytes($"{publicId}:{options.ApiSecret}"));

			_httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authToken);
		}
	}
}
