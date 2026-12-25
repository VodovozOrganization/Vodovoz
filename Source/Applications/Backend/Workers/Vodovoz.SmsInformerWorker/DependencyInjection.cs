using System;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Notifications.Delivery;
using Notifications.Delivery.Max;
using Notifications.Delivery.Sms;
using Notifications.Delivery.Telegram;
using Notifications.Delivery.Vk;
using Sms.External.Interface;
using Sms.External.SmsRu;
using Vodovoz.Services;
using Vodovoz.SmsInformerWorker.Options;
using Vodovoz.SmsInformerWorker.Services;

namespace Vodovoz.SmsInformerWorker
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddSmsInformerWorker(this IServiceCollection services, HostBuilderContext context) => services
			.ConfigureSmsInformerWorker(context)
			.AddSingleton<ILowBalanceNotificationService, LowBalanceNotificationService>()
			.AddSingleton<ISmsSender, SmsRuSendController>()
			.AddSingleton<ISmsBalanceNotifier, SmsRuSendController>()
			.AddSingleton<Func<DateTime>>(_ => () => DateTime.UtcNow)
			.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<SmsNotificationChannelOptions>>().Value;

				return new SmsNotificationChannel(
					sp.GetRequiredService<ISmsSender>(),
					options);
			})
			.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<MaxBotChannelOptions>>().Value;

				return new MaxBotNotificationChannel(
					new HttpClient { Timeout = options.Timeout },
					options);
			})
			.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<VkBotChannelOptions>>().Value;

				return new VkBotNotificationChannel(
					new HttpClient { Timeout = options.Timeout },
					options);
			})
			.AddScoped<INotificationChannel>(sp =>
			{
				var options = sp.GetRequiredService<IOptions<TelegramBotChannelOptions>>().Value;

				return new TelegramBotNotificationChannel(
					new HttpClient { Timeout = options.Timeout },
					options);
			})
			.AddScoped<INotificationChannelSettings>(sp => sp.GetRequiredService<INotificationCascadeSettings>())
			.AddScoped<INotificationCascade, NotificationCascade>()
			;

		public static IServiceCollection ConfigureSmsInformerWorker(this IServiceCollection services, HostBuilderContext context) => services
			.Configure<SmsInformerOptions>(context.Configuration.GetSection(nameof(SmsInformerOptions)))
			.Configure<MaxBotChannelOptions>(context.Configuration.GetSection(nameof(MaxBotChannelOptions)))
			.Configure<VkBotChannelOptions>(context.Configuration.GetSection(nameof(VkBotChannelOptions)))
			.Configure<TelegramBotChannelOptions>(context.Configuration.GetSection(nameof(TelegramBotChannelOptions)))
			.Configure<SmsNotificationChannelOptions>(context.Configuration.GetSection(nameof(SmsNotificationChannelOptions)))
			.Configure<SmsRuConfiguration>(context.Configuration.GetSection(nameof(SmsRuConfiguration)));
	}
}
