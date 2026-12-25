using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DiadocApi.Client.Models;

namespace DiadocApi.Client
{
	/// <summary>
	/// HTTP-клиент сервиса DiadocApi
	/// </summary>
	public class DiadocApiClient : IDiadocApiClient
	{
		private readonly HttpClient _httpClient;
		private readonly JsonSerializerOptions _jsonSerializerOptions = new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true
		};

		public DiadocApiClient(HttpClient httpClient)
		{
			_httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
		}

		/// <inheritdoc/>
		public Task<OrganizationResponse> GetOrganizationByInnAsync(
			string inn,
			string kpp = null,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(inn))
			{
				throw new ArgumentException("Не указан ИНН", nameof(inn));
			}

			var url = $"api/Organizations/GetOrganizationByInn?inn={Uri.EscapeDataString(inn)}";

			if(!string.IsNullOrWhiteSpace(kpp))
			{
				url += $"&kpp={Uri.EscapeDataString(kpp)}";
			}

			return GetAsync<OrganizationResponse>(url, cancellationToken);
		}

		/// <inheritdoc/>
		public Task<List<OrganizationWithCounteragentStatusResponse>> GetOrganizationsByInnListAsync(
			IEnumerable<string> innList,
			CancellationToken cancellationToken = default)
		{
			if(innList == null)
			{
				throw new ArgumentNullException(nameof(innList));
			}

			return PostAsync<List<OrganizationWithCounteragentStatusResponse>>(
				"api/Organizations/GetOrganizationsByInnList",
				new GetOrganizationsByInnListRequest { InnList = new List<string>(innList) },
				cancellationToken);
		}

		private async Task<T> GetAsync<T>(string url, CancellationToken cancellationToken)
		{
			using var response = await _httpClient.GetAsync(url, cancellationToken);
			return await ReadResponseAsync<T>(response);
		}

		private async Task<T> PostAsync<T>(string url, object body, CancellationToken cancellationToken)
		{
			using var content = new StringContent(
				JsonSerializer.Serialize(body),
				Encoding.UTF8,
				"application/json");
			using var response = await _httpClient.PostAsync(url, content, cancellationToken);
			return await ReadResponseAsync<T>(response);
		}

		private async Task<T> ReadResponseAsync<T>(HttpResponseMessage response)
		{
			var body = await response.Content.ReadAsStringAsync();

			if(!response.IsSuccessStatusCode)
			{
				throw new DiadocApiClientException(response.StatusCode, body);
			}

			if(string.IsNullOrWhiteSpace(body))
			{
				return default;
			}

			return JsonSerializer.Deserialize<T>(body, _jsonSerializerOptions);
		}
	}
}
