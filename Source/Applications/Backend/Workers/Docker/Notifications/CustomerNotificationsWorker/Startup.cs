using System;
using System.Net.Http;
using CustomerNotificationsWorker.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Notifications.Delivery;
using Notifications.Delivery.Email;
using Notifications.Delivery.Max;
using Notifications.Delivery.Sms;
using Notifications.Delivery.Telegram;
using Notifications.Delivery.TelegramGateway;
using Notifications.Delivery.Vk;
using Sms.External.Interface;
using Sms.External.SmsRu;
using Telegram.GatewayApi.Client;
using Vodovoz.Services;
using Vodovoz.Services.Notifications;

namespace CustomerNotificationsWorker
{
	/// <summary>
	/// Веб-хостинг: приём вебхуков ботов, привязка клиентов, ответы ботов и отправка OTP через каскад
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
			services.Configure<OtpApiOptions>(Configuration.GetSection(OtpApiOptions.Path));
			services.Configure<MaxBotChannelOptions>(
				Configuration.GetSection(nameof(MaxBotChannelOptions)));
			services.Configure<VkBotChannelOptions>(
				Configuration.GetSection(nameof(VkBotChannelOptions)));
			services.Configure<TelegramBotChannelOptions>(
				Configuration.GetSection(nameof(TelegramBotChannelOptions)));
			services.Configure<EmailChannelOptions>(
				Configuration.GetSection(nameof(EmailChannelOptions)));
			services.Configure<TelegramGatewayChannelOptions>(
				Configuration.GetSection(nameof(TelegramGatewayChannelOptions)));
			services.Configure<SmsRuConfiguration>(
				Configuration.GetSection(nameof(SmsRuConfiguration)));
			services.Configure<SmsNotificationChannelOptions>(
				Configuration.GetSection(nameof(SmsNotificationChannelOptions)));

			services.AddTelegramGatewayApiClient(Configuration);

			services.AddScoped<IMessengerBindingService, MessengerBindingService>();
			services.AddScoped<IMessengerReplySender, MessengerReplySender>();
			services.AddSingleton<IOtpSendGuard, OtpSendGuard>();
			services.AddSingleton<Func<DateTime>>(_ => () => DateTime.UtcNow);
			services.AddScoped<IEmailMessageSender, MassTransitEmailMessageSender>();
			services.AddScoped<ISmsSender, SmsRuSendController>();

			services.AddScoped<INotificationChannelSettings>(
				sp => sp.GetRequiredService<INotificationCascadeSettings>());
			services.AddScoped<INotificationCascade, NotificationCascade>();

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

			services.AddScoped<INotificationChannel>(sp =>
				new EmailNotificationChannel(
					sp.GetRequiredService<IEmailMessageSender>(),
					sp.GetRequiredService<IOptions<EmailChannelOptions>>().Value));

			services.AddScoped<INotificationChannel>(sp =>
				new TelegramGatewayNotificationChannel(
					sp.GetRequiredService<ITelegramGatewayApiClient>(),
					sp.GetRequiredService<IOptions<TelegramGatewayChannelOptions>>().Value));

			services.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<SmsNotificationChannelOptions>>().Value;

				return new SmsNotificationChannel(
					sp.GetRequiredService<ISmsSender>(),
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
