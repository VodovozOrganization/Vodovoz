using CloudPaymentsApi.Library.Configs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace CloudPaymentsApi.Client
{
	public static class CloudPaymentsApiExtensions
	{
		public static IServiceCollection AddCloudPaymentsApiClient(
			this IServiceCollection services,
			IConfiguration configuration)
		{
			ConfigureOptions(services, configuration);
			
			services.AddHttpClient<ICloudPaymentsApiClient, CloudPaymentsApiClient>(client =>
			{
				client.Timeout = TimeSpan.FromSeconds(30);
			});

			return services;
		}

		private static void ConfigureOptions(IServiceCollection services, IConfiguration configuration)
		{
			services
				.Configure<CloudPaymentsOptions>(configuration.GetSection("CloudPayments"));
		}
	}
}
