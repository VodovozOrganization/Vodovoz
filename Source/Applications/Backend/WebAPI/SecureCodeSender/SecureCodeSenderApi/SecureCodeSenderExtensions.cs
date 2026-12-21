using System;
using System.Net.Http;
using MassTransit;
using MessageTransport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using QS.DomainModel.UoW;
using QS.HistoryLog;
using QS.Project.Core;
using QS.Utilities.Numeric;
using RabbitMQ.EmailSending.Contracts;
using RabbitMQ.MailSending;
using SecureCodeSenderApi.Configs;
using SecureCodeSenderApi.Services;
using SecureCodeSenderApi.Services.Validators;
using Sms.External.Interface;
using Sms.External.SmsRu;
using Telegram.GatewayApi.Client;
using Vodovoz.Core.Data.NHibernate;
using Vodovoz.Infrastructure.Persistance;
using Vodovoz.Infrastructure.WebApi.Caching.Garnet;
using Vodovoz.Presentation.WebApi;

namespace SecureCodeSenderApi
{
	/// <summary>
	/// Расширения для апи
	/// </summary>
	public static class SecureCodeSenderExtensions
	{
		/// <summary>
		/// Добавление всех необходимых зависимостей и регистраций
		/// </summary>
		/// <param name="services">Контейнер</param>
		/// <param name="configuration">Конфигурация</param>
		/// <returns></returns>
		public static IServiceCollection AddSecureCodeSenderApi(this IServiceCollection services, IConfiguration configuration)
		{
			services
				.AddMappingAssemblies(
					typeof(QS.Project.HibernateMapping.UserBaseMap).Assembly,
					typeof(Vodovoz.Data.NHibernate.AssemblyFinder).Assembly,
					typeof(QS.Banks.Domain.Bank).Assembly,
					typeof(QS.HistoryLog.HistoryMain).Assembly,
					typeof(QS.Project.Domain.TypeOfEntity).Assembly,
					typeof(QS.Attachments.Domain.Attachment).Assembly,
					typeof(Vodovoz.Settings.Database.AssemblyFinder).Assembly
				)
				.AddDatabaseConnection()
				.AddCore()
				.AddTrackedUoW()
				.AddInfrastructure()
				.AddDependencyGroup(configuration)
				.AddRabbitConfig(configuration)
				.AddMessageTransportSettings()
				.AddMassTransit(busConf =>
				{
					busConf.AddRequestClient<SentEmailResponse>(
						new Uri($"exchange:{configuration.GetValue<string>("RabbitOptions:AuthorizationCodesExchange")}"));
					busConf.ConfigureRabbitMq((rabbitMq, context) => rabbitMq.AddSendAuthorizationCodesByEmailTopology(context));
				})
				.AddVersioning();

			Vodovoz.Data.NHibernate.DependencyInjection.AddStaticScopeForEntity(services);
			services.AddStaticHistoryTracker();

			return services;
		}
		
		/// <summary>
		/// Добавление зависимостей
		/// </summary>
		/// <param name="services">Контейнер</param>
		/// <returns></returns>
		private static IServiceCollection AddDependencyGroup(this IServiceCollection services, IConfiguration configuration)
		{
			services
				.Configure<SmsRuConfiguration>(conf => configuration.GetSection("SmsRuConfiguration").Bind(conf))
				.Configure<SenderOptions>(options => configuration.GetSection(SenderOptions.Path).Bind(options))
				.Configure<NotificationApiOptions>(options => configuration.GetSection(NotificationApiOptions.Path).Bind(options));

			services.AddHttpClient<INotificationApiClient, NotificationApiClient>((sp, client) =>
			{
				var options = sp.GetRequiredService<IOptions<NotificationApiOptions>>().Value;

				client.BaseAddress = string.IsNullOrWhiteSpace(options.BaseUrl)
					? null
					: new Uri(options.BaseUrl);
				client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 30);

				if(!string.IsNullOrWhiteSpace(options.ApiKey))
				{
					client.DefaultRequestHeaders.Add("X-Api-Key", options.ApiKey);
				}
			});

			services
				.AddScoped(sp => sp.GetService<IUnitOfWorkFactory>().CreateWithoutRoot())
				.AddScoped<ISecureCodeHandler, SecureCodeHandler>()
				.AddScoped<IEmailSecureCodeSender, EmailSecureCodeSender>()
				.AddScoped<ISecureCodeServiceValidator, SecureCodeServiceValidator>()
				.AddScoped<IIpValidator, IpValidator>()
				.AddScoped<IEmailMethodValidator, EmailMethodValidator>()
				.AddScoped<IUserPhoneValidator, UserPhoneValidator>()
				.AddScoped<ISecureCodeValidator, SecureCodeValidator>()
				.AddScoped(s => new PhoneValidator(PhoneFormat.RussiaOnlyShort))
				.AddScoped<ISmsSender, SmsRuSendController>()
				.AddTelegramGatewayApiClient(configuration)
				.AddWebApiGarnetConnection()
				.AddScoped<ISecureCodeSendAttemptLimiter, GarnetSecureCodeSendAttemptLimiter>()
				;
			
			return services;
		}
	}
}
