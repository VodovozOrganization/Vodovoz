using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Vodovoz.Settings;
using Vodovoz.Settings.CustomerOrders;

namespace Vodovoz.Additions.Mindbox
{
	/// <summary>
	/// Клиент получения баланса бонусов Mindbox через CustomerOrdersApi
	/// </summary>
	public interface IMindboxBalanceApiClient
	{
		Task<MindboxBalanceApiResult> GetAsync(int erpCounterpartyId, CancellationToken cancellationToken);
	}

	public sealed class MindboxBalanceApiClient : IMindboxBalanceApiClient
	{
		private const string MethodUri = "api/v8.0/GetMindboxBalance";
		private const string InternalApiKeyHeader = "X-Internal-Api-Key";

		private readonly HttpClient _httpClient;
		private readonly ICustomerOrdersApiSettings _settings;
		private readonly ILogger<MindboxBalanceApiClient> _logger;

		public MindboxBalanceApiClient(
			HttpClient httpClient,
			ICustomerOrdersApiSettings settings,
			ILogger<MindboxBalanceApiClient> logger)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		public async Task<MindboxBalanceApiResult> GetAsync(int erpCounterpartyId, CancellationToken cancellationToken)
		{
			string baseUrl;
			string token;

			try
			{
				baseUrl = _settings.BaseUrl;
				token = _settings.InternalToken;
			}
			catch(SettingException exception)
			{
				_logger.LogWarning(
					exception,
					"Не настроены параметры CustomerOrdersApi для получения баланса Mindbox");

				return MindboxBalanceApiResult.Unavailable();
			}

			if(string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(token))
			{
				_logger.LogWarning(
					"Не заполнены CustomerOrdersApi.BaseUrl или CustomerOrdersApi.InternalToken");

				return MindboxBalanceApiResult.Unavailable();
			}

			var requestUri = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), MethodUri);
			using(var request = new HttpRequestMessage(HttpMethod.Post, requestUri))
			{
				request.Headers.TryAddWithoutValidation(InternalApiKeyHeader, token);
				request.Content = new StringContent(
					JsonConvert.SerializeObject(new { erpCounterpartyId }),
					Encoding.UTF8,
					"application/json");

				try
				{
					using(var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
					{
						if(!response.IsSuccessStatusCode)
						{
							_logger.LogWarning(
								"CustomerOrdersApi вернул {StatusCode} при получении баланса Mindbox для контрагента {ErpCounterpartyId}",
								response.StatusCode,
								erpCounterpartyId);

							return MindboxBalanceApiResult.Unavailable();
						}

						var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
						var result = JsonConvert.DeserializeObject<MindboxBalanceApiResult>(content);

						return result ?? MindboxBalanceApiResult.Unavailable();
					}
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				catch(Exception exception)
				{
					_logger.LogWarning(
						exception,
						"Не удалось получить баланс Mindbox через CustomerOrdersApi для контрагента {ErpCounterpartyId}",
						erpCounterpartyId);

					return MindboxBalanceApiResult.Unavailable();
				}
			}
		}
	}

	public sealed class MindboxBalanceApiResult
	{
		[JsonProperty("isAvailable")]
		public bool IsAvailable { get; set; }

		[JsonProperty("balance")]
		public int? Balance { get; set; }

		[JsonProperty("pending")]
		public int? Pending { get; set; }

		[JsonProperty("expiring")]
		public MindboxBalanceExpiringApiResult Expiring { get; set; }

		public static MindboxBalanceApiResult Unavailable() => new MindboxBalanceApiResult { IsAvailable = false };
	}

	public sealed class MindboxBalanceExpiringApiResult
	{
		[JsonProperty("amount")]
		public int Amount { get; set; }

		[JsonProperty("date")]
		public DateTime? Date { get; set; }
	}
}
