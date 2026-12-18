using System;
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

			var url = $"api/organizations/by-inn?inn={Uri.EscapeDataString(inn)}";

			if(!string.IsNullOrWhiteSpace(kpp))
			{
				url += $"&kpp={Uri.EscapeDataString(kpp)}";
			}

			return GetAsync<OrganizationResponse>(url, cancellationToken);
		}

		/// <inheritdoc/>
		public Task<OrganizationResponse> GetOrganizationByIdAsync(
			string orgId,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(orgId))
			{
				throw new ArgumentException("Не указан идентификатор организации", nameof(orgId));
			}

			return GetAsync<OrganizationResponse>(
				$"api/organizations/by-id?orgId={Uri.EscapeDataString(orgId)}",
				cancellationToken);
		}

		/// <inheritdoc/>
		public Task<PreparedDocumentResponse> PrepareUpdAsync(
			PrepareUpdRequest request,
			CancellationToken cancellationToken = default)
		{
			return PostAsync<PreparedDocumentResponse>("api/documents/prepare-upd", request, cancellationToken);
		}

		/// <inheritdoc/>
		public Task<SendDocumentResponse> SendDocumentAsync(
			SendDocumentRequest request,
			CancellationToken cancellationToken = default)
		{
			return PostAsync<SendDocumentResponse>("api/documents/send", request, cancellationToken);
		}

		/// <inheritdoc/>
		public Task<string> InviteCounteragentAsync(
			InviteCounteragentRequest request,
			CancellationToken cancellationToken = default)
		{
			return PostAsync<string>("api/counteragents/invite", request, cancellationToken);
		}

		/// <inheritdoc/>
		public Task<DocumentResponse> GetDocumentAsync(
			string messageId,
			string entityId,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(entityId))
			{
				throw new ArgumentException("Не указаны messageId/entityId");
			}

			return GetAsync<DocumentResponse>(
				$"api/documents/{Uri.EscapeDataString(messageId)}/{Uri.EscapeDataString(entityId)}",
				cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<byte[]> GetDocumentContentAsync(
			string messageId,
			string entityId,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(entityId))
			{
				throw new ArgumentException("Не указаны messageId/entityId");
			}

			using var response = await _httpClient.GetAsync(
				$"api/documents/{Uri.EscapeDataString(messageId)}/{Uri.EscapeDataString(entityId)}/content",
				cancellationToken);

			if(!response.IsSuccessStatusCode)
			{
				throw new DiadocApiClientException(
					response.StatusCode,
					await response.Content.ReadAsStringAsync());
			}

			return await response.Content.ReadAsByteArrayAsync();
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
