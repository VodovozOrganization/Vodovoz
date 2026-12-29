using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mindbox.Library.Contracts;
using Vodovoz.Settings.Database.Mindbox;

namespace Mindbox.Library.Services
{
	/// <inheritdoc />
	public sealed class MindboxClient : IMindboxClient
	{
		private const string HttpClientName = nameof(MindboxClient);

		private static readonly JsonSerializerOptions _jsonSerializerOptions = new JsonSerializerOptions
		{
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		};
		private static readonly string[] _testForbiddenNames = { "externalid", "externalID" };
		private static readonly string[] _prodForbiddenNames = { "erptestID", "erptestOrderID", "Customertest" };

		private readonly HttpClient _httpClient;
		private readonly IMindboxSettings _settings;
		private readonly ILogger<MindboxClient> _logger;

		public MindboxClient(
			IHttpClientFactory httpClientFactory,
			IMindboxSettings settings,
			ILogger<MindboxClient> logger)
		{
			if(httpClientFactory is null)
			{
				throw new ArgumentNullException(nameof(httpClientFactory));
			}

			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_httpClient = httpClientFactory.CreateClient(HttpClientName);
			_httpClient.Timeout = Timeout.InfiniteTimeSpan;
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> CreateCustomerAsync(
			MindboxCustomerRequest request,
			Guid transactionId,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var externalId = request.Customer?.Ids?.ExternalId;
			var stopwatch = Stopwatch.StartNew();

			try
			{
				var url = BuildOperationUrl(transactionId, request.DeviceUuid);
				var json = SerializeRequest(request);

				_logger.LogDebug(
					"Отправка клиента в Mindbox: externalId={ExternalId}, transactionId={TransactionId}, operation={Operation}, pointOfContact={PointOfContact}, deviceUUID={DeviceUuid}",
					externalId,
					transactionId,
					_settings.CreateCustomerOperation,
					request.PointOfContact,
					request.DeviceUuid);

				return await SendOperationAsync(
					json,
					url,
					externalId,
					transactionId,
					_settings.CreateCustomerOperation,
					GetDefaultTimeoutSeconds(),
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Ошибка подготовки запроса в Mindbox: externalId={ExternalId}, transactionId={TransactionId}",
					externalId,
					transactionId);

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> CalculateProductListAsync(
			MindboxCalculateProductListRequest request,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var stopwatch = Stopwatch.StartNew();

			try
			{
				var url = BuildCalculateProductListUrl();
				var json = SerializeRequest(request);

				return await SendOperationAsync(
					json,
					url,
					null,
					Guid.Empty,
					_settings.CalculateProductListOperation,
					GetDefaultTimeoutSeconds(),
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка подготовки запроса CalculateProductList в Mindbox");

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		private string BuildCalculateProductListUrl()
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');

			return $"{baseUrl}/v3/operations/sync"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.CalculateProductListOperation)}";
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> CalculateAuthorizedCartAsync(
			MindboxAuthorizedCartRequest request,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var stopwatch = Stopwatch.StartNew();
			var timeoutSeconds = _settings.AuthorizedCartTimeoutSeconds > 0
				? _settings.AuthorizedCartTimeoutSeconds
				: 3;

			try
			{
				var url = BuildAuthorizedCartUrl();
				var json = SerializeRequest(request);

				return await SendOperationAsync(
					json,
					url,
					null,
					Guid.Empty,
					_settings.CalculateAuthorizedCartOperation,
					timeoutSeconds,
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка подготовки запроса CalculateAuthorizedCart в Mindbox");

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> CreateAuthorizedLoyaltyOrderAsync(
			MindboxLoyaltyOrderRequest request,
			Guid transactionId,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var stopwatch = Stopwatch.StartNew();
			var timeoutSeconds = _settings.AuthorizedLoyaltyOrderTimeoutSeconds > 0
				? _settings.AuthorizedLoyaltyOrderTimeoutSeconds
				: 10;

			try
			{
				var url = BuildLoyaltyOrderUrl(transactionId);
				var json = SerializeRequest(request);

				return await SendOperationAsync(
					json,
					url,
					null,
					transactionId,
					_settings.CreateAuthorizedLoyaltyOrderOperation,
					timeoutSeconds,
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка подготовки запроса CreateAuthorizedLoyaltyOrder в Mindbox");

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> UpdateOrderLinesStatusAsync(
			MindboxOrderLinesStatusRequest request,
			Guid transactionId,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var stopwatch = Stopwatch.StartNew();

			try
			{
				var url = BuildOrderLinesStatusUrl(transactionId);
				var json = SerializeRequest(request);

				return await SendOperationAsync(
					json,
					url,
					null,
					transactionId,
					_settings.UpdateOrderLinesStatusOperation,
					_settings.UpdateOrderLinesStatusTimeoutSeconds > 0
						? _settings.UpdateOrderLinesStatusTimeoutSeconds
						: 10,
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка подготовки запроса изменения статуса позиций Mindbox");

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> GetOrderInfoAsync(
			MindboxGetOrderInfoRequest request,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var stopwatch = Stopwatch.StartNew();

			try
			{
				var url = BuildGetOrderInfoUrl();
				var json = SerializeRequest(request);

				return await SendOperationAsync(
					json,
					url,
					null,
					Guid.Empty,
					_settings.GetOrderInfoOperation,
					_settings.GetOrderInfoTimeoutSeconds > 0
						? _settings.GetOrderInfoTimeoutSeconds
						: 3,
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка подготовки запроса GetOrderInfo Mindbox");

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> GetBalanceHistoryAsync(
			MindboxGetBalanceHistoryRequest request,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var stopwatch = Stopwatch.StartNew();

			try
			{
				var url = BuildGetBalanceHistoryUrl();
				var json = SerializeRequest(request);

				return await SendOperationAsync(
					json,
					url,
					null,
					Guid.Empty,
					_settings.GetBalanceHistoryOperation,
					_settings.GetBalanceHistoryTimeoutSeconds > 0
						? _settings.GetBalanceHistoryTimeoutSeconds
						: 3,
					stopwatch,
					cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка подготовки запроса GetBalanceHistory Mindbox");

				return CreateRequestFailure(ex, stopwatch.ElapsedMilliseconds);
			}
		}

		private string BuildGetBalanceHistoryUrl()
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');

			return $"{baseUrl}/v3/operations/sync"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.GetBalanceHistoryOperation)}";
		}

		private string BuildGetOrderInfoUrl()
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');

			return $"{baseUrl}/v3/operations/sync"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.GetOrderInfoOperation)}";
		}

		private string BuildOrderLinesStatusUrl(Guid transactionId)
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');

			return $"{baseUrl}/v3/operations/sync"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.UpdateOrderLinesStatusOperation)}"
				+ $"&transactionId={transactionId:D}";
		}

		private string BuildLoyaltyOrderUrl(Guid transactionId)
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');

			return $"{baseUrl}/v3/operations/sync"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.CreateAuthorizedLoyaltyOrderOperation)}"
				+ $"&transactionId={transactionId:D}";
		}

		private string BuildAuthorizedCartUrl()
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');

			return $"{baseUrl}/v3/operations/sync"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.CalculateAuthorizedCartOperation)}";
		}

		private string SerializeRequest<T>(T request)
		{
			var json = JsonSerializer.Serialize(request, _jsonSerializerOptions);

			ValidateEnvironment(json);

			return json;
		}

		private int GetDefaultTimeoutSeconds()
		{
			return _settings.TimeoutSeconds > 0 ? _settings.TimeoutSeconds : 10;
		}

		private async Task<MindboxOperationResult> SendOperationAsync(
			string json,
			string url,
			string externalId,
			Guid transactionId,
			string operation,
			int timeoutSeconds,
			Stopwatch stopwatch,
			CancellationToken cancellationToken)
		{
			if(!_settings.IsEnabled)
			{
				var result = MindboxOperationResult.Failure(
					MindboxSendOutcome.ConfigurationError,
					0,
					"Disabled",
					"Интеграция Mindbox отключена",
					null,
					stopwatch.ElapsedMilliseconds,
					null);

				LogResult(externalId, transactionId, result, operation);
				return result;
			}

			using(var content = new StringContent(json, Encoding.UTF8, "application/json"))
			using(var httpRequest = CreateRequest(url, content))
			using(var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
			{
				timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

				try
				{
					using(var response = await _httpClient
						.SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, timeoutCts.Token)
						.ConfigureAwait(false))
					{
						// В netstandard2.0 нет перегрузки ReadAsStringAsync с CancellationToken.
						// Чтение тела уже выполнено SendAsync с HttpCompletionOption.ResponseContentRead.
						timeoutCts.Token.ThrowIfCancellationRequested();
						var rawResponse = await response.Content.ReadAsStringAsync();
						timeoutCts.Token.ThrowIfCancellationRequested();
						stopwatch.Stop();

						var result = MapResponse((int)response.StatusCode, rawResponse, stopwatch.ElapsedMilliseconds);
						LogResult(externalId, transactionId, result, operation);

						return result;
					}
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				catch(OperationCanceledException)
				{
					stopwatch.Stop();

					var result = MindboxOperationResult.Transient(
						0,
						"Timeout",
						"Превышено время ожидания ответа Mindbox",
						stopwatch.ElapsedMilliseconds);

					LogResult(externalId, transactionId, result, operation);
					return result;
				}
				catch(HttpRequestException ex)
				{
					stopwatch.Stop();

					var result = MindboxOperationResult.Transient(
						0,
						"ConnectionError",
						ex.Message,
						stopwatch.ElapsedMilliseconds);

					LogResult(externalId, transactionId, result, operation);
					return result;
				}
			}
		}

		private void ValidateEnvironment(string json)
		{
			var expectedEndpointId = _settings.IsTest
				? _settings.TestEndpointId
				: _settings.ProdEndpointId;

			if(_settings.Environment == Vodovoz.Settings.Database.Mindbox.MindboxEnvironment.Unknown
				|| !string.Equals(_settings.EndpointId, expectedEndpointId, StringComparison.Ordinal))
			{
				var endpointMessage =
					$"Неверный контур Mindbox: environment={_settings.Environment}, endpoint={_settings.EndpointId}, expected={expectedEndpointId}. Запрос не отправлен.";

				_logger.LogError(
					"Неверный контур Mindbox: environment={Environment}, endpoint={EndpointId}, expected={ExpectedEndpointId}",
					_settings.Environment,
					_settings.EndpointId,
					expectedEndpointId);

				throw new MindboxConfigurationException(endpointMessage);
			}

			var forbiddenNames = _settings.IsTest
				? _testForbiddenNames
				: _prodForbiddenNames;
			var violation = FindForbiddenProperty(json, forbiddenNames);

			if(violation is null)
			{
				return;
			}

			var message =
				$"Нарушение контура Mindbox {_settings.Environment}: в запросе обнаружено поле {violation}. Запрос не отправлен.";

			_logger.LogError(
				"Нарушение контура Mindbox: environment={Environment}, endpoint={EndpointId}, field={Field}",
				_settings.Environment,
				_settings.EndpointId,
				violation);

			throw new MindboxConfigurationException(message);
		}

		private static string FindForbiddenProperty(string json, IReadOnlyCollection<string> forbiddenNames)
		{
			foreach(var name in forbiddenNames)
			{
				if(json.IndexOf($"\"{name}\":", StringComparison.Ordinal) >= 0)
				{
					return name;
				}
			}

			return null;
		}

		private HttpRequestMessage CreateRequest(string url, HttpContent content)
		{
			var request = new HttpRequestMessage(HttpMethod.Post, url)
			{
				Content = content
			};

			request.Headers.Authorization = new AuthenticationHeaderValue("SecretKey", _settings.SecretKey);
			request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

			return request;
		}

		private string BuildOperationUrl(Guid transactionId, string deviceUuid)
		{
			var baseUrl = _settings.BaseUrl.TrimEnd('/');
			var operationType = string.IsNullOrWhiteSpace(_settings.CreateCustomerOperationType)
				? "sync"
				: _settings.CreateCustomerOperationType.Trim().ToLowerInvariant();

			if(operationType != "sync" && operationType != "async")
			{
				throw new InvalidOperationException(
					$"Некорректный тип операции Mindbox: {_settings.CreateCustomerOperationType}. Ожидается sync или async.");
			}

			var url = $"{baseUrl}/v3/operations/{operationType}"
				+ $"?endpointId={Uri.EscapeDataString(_settings.EndpointId)}"
				+ $"&operation={Uri.EscapeDataString(_settings.CreateCustomerOperation)}";

			if(!string.IsNullOrWhiteSpace(deviceUuid))
			{
				url += $"&deviceUUID={Uri.EscapeDataString(deviceUuid)}";
			}

			return url + $"&transactionId={transactionId:D}";
		}

		private static MindboxOperationResult CreateRequestFailure(Exception ex, long durationMs)
		{
			var isConfigurationError = ex is MindboxConfigurationException;

			return MindboxOperationResult.Failure(
				isConfigurationError
					? MindboxSendOutcome.ConfigurationError
					: MindboxSendOutcome.ProtocolError,
				0,
				isConfigurationError ? "ConfigurationError" : "RequestError",
				ex.Message,
				null,
				durationMs,
				null);
		}

		private static MindboxOperationResult MapResponse(int httpStatusCode, string rawResponse, long durationMs)
		{
			var response = TryDeserialize(rawResponse);
			var status = response?.Status;
			var errorMessage = BuildErrorMessage(response, httpStatusCode);
			var errorId = response?.ErrorId;

			if(httpStatusCode == 200)
			{
				if(string.IsNullOrWhiteSpace(status))
				{
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.ProtocolError,
						httpStatusCode,
						status,
						"Mindbox вернул HTTP 200 без статуса ответа",
						errorId,
						durationMs,
						rawResponse);
				}

				var responseStatus = MindboxStatusParser.Parse<MindboxResponseStatus>(status);

				if(responseStatus == MindboxResponseStatus.Success
					|| responseStatus == MindboxResponseStatus.TransactionAlreadyProcessed)
				{
					return MindboxOperationResult.Success(httpStatusCode, status, durationMs, rawResponse);
				}

				if(responseStatus == MindboxResponseStatus.ValidationError)
				{
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.ValidationError,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
				}

				return MindboxOperationResult.Failure(
					MindboxSendOutcome.ProtocolError,
					httpStatusCode,
					status,
					errorMessage,
					errorId,
					durationMs,
					rawResponse);
			}

			switch(httpStatusCode)
			{
				case 400:
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.ProtocolError,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
				case 401:
				case 403:
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.Unauthorized,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
				case 404:
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.NotFound,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
				case 429:
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.RateLimited,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
				case 500:
				case 502:
				case 503:
				case 504:
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.TransientError,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
				default:
					// Остальные ответы (в том числе 501, 505) не повторяем:
					// повтор вернёт тот же результат.
					return MindboxOperationResult.Failure(
						MindboxSendOutcome.ProtocolError,
						httpStatusCode,
						status,
						errorMessage,
						errorId,
						durationMs,
						rawResponse);
			}
		}

		private void LogResult(
			string externalId,
			Guid transactionId,
			MindboxOperationResult result,
			string operation = null)
		{
			_logger.LogDebug(
				"Ответ Mindbox: environment={Environment}, externalId={ExternalId}, transactionId={TransactionId}, operation={Operation}, httpCode={HttpCode}, status={Status}, errorId={ErrorId}, durationMs={DurationMs}, outcome={Outcome}",
				_settings.Environment,
				externalId,
				transactionId,
				operation ?? _settings.CreateCustomerOperation,
				result.HttpStatusCode,
				result.Status,
				result.ErrorId,
				result.DurationMs,
				result.Outcome);
		}

		private static MindboxResponse TryDeserialize(string rawResponse)
		{
			if(string.IsNullOrWhiteSpace(rawResponse))
			{
				return null;
			}

			try
			{
				return JsonSerializer.Deserialize<MindboxResponse>(rawResponse);
			}
			catch(JsonException)
			{
				return null;
			}
		}

		private static string BuildErrorMessage(MindboxResponse response, int httpStatusCode)
		{
			if(response is null)
			{
				return $"Mindbox вернул HTTP {httpStatusCode}";
			}

			if(!string.IsNullOrWhiteSpace(response.ErrorMessage))
			{
				return response.ErrorMessage;
			}

			if(response.ValidationMessages != null && response.ValidationMessages.Count > 0)
			{
				var messages = new List<string>();

				foreach(var validationMessage in response.ValidationMessages)
				{
					messages.Add(string.IsNullOrWhiteSpace(validationMessage.Location)
						? validationMessage.Message
						: $"{validationMessage.Location}: {validationMessage.Message}");
				}

				return string.Join("; ", messages);
			}

			return string.IsNullOrWhiteSpace(response.Status)
				? $"Mindbox вернул HTTP {httpStatusCode}"
				: $"Mindbox вернул статус {response.Status}";
		}
	}
}
