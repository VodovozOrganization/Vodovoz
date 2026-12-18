using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DiadocApi.Client.Configs;
using DiadocApi.Client.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DiadocApi.Client
{
	/// <summary>
	/// Клиент HTTP API Диадока
	/// </summary>
	public interface IDiadocApiClient
	{
		Task<OrganizationResponse> GetOrganizationByInnAsync(string inn, string kpp = null, CancellationToken cancellationToken = default);
		Task<OrganizationResponse> GetOrganizationByIdAsync(string orgId, CancellationToken cancellationToken = default);
		Task<PreparedDocumentResponse> PrepareUpdAsync(PrepareUpdRequest request, CancellationToken cancellationToken = default);
		Task<SendDocumentResponse> SendDocumentAsync(SendDocumentRequest request, CancellationToken cancellationToken = default);
		Task<string> InviteCounteragentAsync(InviteCounteragentRequest request, CancellationToken cancellationToken = default);
		Task<DocumentResponse> GetDocumentAsync(string messageId, string entityId, CancellationToken cancellationToken = default);
		Task<byte[]> GetDocumentContentAsync(string messageId, string entityId, CancellationToken cancellationToken = default);
	}

	public static class DiadocApiClientServiceCollectionExtensions
	{
		public static IServiceCollection AddDiadocApiClient(this IServiceCollection services, string baseAddress)
		{
			services.Configure<DiadocApiClientOptions>(options => options.BaseAddress = baseAddress);
			return services.AddDiadocApiClientCore();
		}

		public static IServiceCollection AddDiadocApiClient(this IServiceCollection services, IConfiguration configuration)
		{
			services.Configure<DiadocApiClientOptions>(
				options => configuration.GetSection(DiadocApiClientOptions.Path).Bind(options));
			return services.AddDiadocApiClientCore();
		}

		public static IServiceCollection AddDiadocApiClient(this IServiceCollection services)
		{
			return services.AddDiadocApiClientCore();
		}

		private static IServiceCollection AddDiadocApiClientCore(this IServiceCollection services)
		{
			services.AddHttpClient<IDiadocApiClient, DiadocApiClient>((provider, client) =>
			{
				var options = provider.GetRequiredService<IOptions<DiadocApiClientOptions>>().Value;

				if(!string.IsNullOrWhiteSpace(options.BaseAddress))
				{
					client.BaseAddress = new Uri(options.BaseAddress.TrimEnd('/') + "/");
				}
			});

			return services;
		}
	}
}
