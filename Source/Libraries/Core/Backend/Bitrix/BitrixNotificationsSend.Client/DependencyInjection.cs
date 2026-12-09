using Microsoft.Extensions.DependencyInjection;
using System;
using Vodovoz.Settings.Notifications;

namespace BitrixNotificationsSend.Client
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddBitrixNotificationsSendClient(this IServiceCollection services)
		{
			services
				.AddHttpClient<IBitrixNotificationsSendClient, BitrixNotificationsSendClient>((sp, client) =>
				{
					var bitrixSettings = sp.GetRequiredService<IBitrixNotificationsSendSettings>();
					client.BaseAddress = new Uri(bitrixSettings.BitrixBaseUrl);
					client.DefaultRequestHeaders.Accept.Clear();
					client.Timeout = bitrixSettings.ClientTimeout;
				});

			services
				.AddHttpClient<IBitrixDealsClient, BitrixDealsClient>((sp, client) =>
				{
					var bitrixSettings = sp.GetRequiredService<IBitrixNotificationsSendSettings>();
					client.BaseAddress = new Uri(bitrixSettings.BitrixDealsBaseUrl);
					client.DefaultRequestHeaders.Accept.Clear();
					client.Timeout = TimeSpan.FromSeconds(120);
				});

			services
				.AddHttpClient<IMovementDocumentBitrixDealsClient, MovementDocumentBitrixDealsClient>((sp, client) =>
				{
					var bitrixSettings = sp.GetRequiredService<IBitrixNotificationsSendSettings>();
					client.BaseAddress = new Uri(bitrixSettings.BitrixDealsBaseUrl);
					client.DefaultRequestHeaders.Accept.Clear();
					client.Timeout = TimeSpan.FromSeconds(120);
				});

			return services;
		}
	}
}
