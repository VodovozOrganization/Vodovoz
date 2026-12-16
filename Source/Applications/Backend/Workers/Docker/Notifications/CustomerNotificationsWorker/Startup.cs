using System;
using System.Net.Http;
using CustomerNotificationsWorker.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Notifications.Delivery;
using Notifications.Delivery.Max;
using Notifications.Delivery.Telegram;
using Notifications.Delivery.Vk;
using Vodovoz.Services.Notifications;

namespace CustomerNotificationsWorker
{
	/// <summary>
	/// Веб-хостинг для приёма вебхуков ботов: привязка клиентов к мессенджерам и ответы ботов
	/// </summary>
	public class Startup
	{
		public Startup(IConfiguration configuration)
		{
			Configuration = configuration;
		}

		public IConfiguration Configuration { get; }

		public void ConfigureServices(IServiceCollection services)
		{
			services.AddControllers();

			services.Configure<MessengerWebhooksOptions>(
				Configuration.GetSection(MessengerWebhooksOptions.Path));
			services.Configure<MaxBotChannelOptions>(
				Configuration.GetSection(nameof(MaxBotChannelOptions)));
			services.Configure<VkBotChannelOptions>(
				Configuration.GetSection(nameof(VkBotChannelOptions)));
			services.Configure<TelegramBotChannelOptions>(
				Configuration.GetSection(nameof(TelegramBotChannelOptions)));

			services.AddScoped<IMessengerBindingService, MessengerBindingService>();
			services.AddScoped<IMessengerReplySender, MessengerReplySender>();

			services.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<MaxBotChannelOptions>>().Value;

				return new MaxBotNotificationChannel(
					new HttpClient { Timeout = options.Timeout },
					options);
			});

			services.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<VkBotChannelOptions>>().Value;

				return new VkBotNotificationChannel(
					new HttpClient { Timeout = options.Timeout },
					options);
			});

			services.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<TelegramBotChannelOptions>>().Value;

				return new TelegramBotNotificationChannel(
					new HttpClient { Timeout = options.Timeout },
					options);
			});
		}

		public void Configure(IApplicationBuilder app)
		{
			app.UseRouting();
			app.UseEndpoints(endpoints => endpoints.MapControllers());
		}
	}
}
