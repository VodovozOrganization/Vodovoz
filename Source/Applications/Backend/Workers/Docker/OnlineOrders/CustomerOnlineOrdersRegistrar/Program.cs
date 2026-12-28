using Autofac.Extensions.DependencyInjection;
using CustomerNotifications.Application.Builders;
using CustomerNotifications.Contracts;
using CustomerOnlineOrdersRegistrar.V3.Factories;
using CustomerOnlineOrdersRegistrar.V4.Factories;
using CustomerOnlineOrdersRegistrar.V5.Factories;
using CustomerOnlineOrdersRegistrar.V6.Factories;
using CustomerOrdersApi.Library;
using DriverApi.Notifications.Client;
using MassTransit;
using MessageTransport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mindbox.Library;
using NLog.Extensions.Logging;
using Notifications.Infrastructure;
using Osrm;
using QS.Attachments.Domain;
using QS.Banks.Domain;
using QS.HistoryLog;
using QS.Project.Core;
using QS.Project.Domain;
using QS.Project.HibernateMapping;
using Notifications.Core;
using Vodovoz;
using Vodovoz.Core.Application;
using Vodovoz.Core.Application.Logistics;
using Vodovoz.Core.Data.NHibernate;
using Vodovoz.Core.Data.NHibernate.Mappings;
using Vodovoz.Data.NHibernate;
using Vodovoz.Infrastructure.Persistance;
using Vodovoz.Services.Logistics;
using Vodovoz.Trackers;
using AssemblyFinder = Vodovoz.Data.NHibernate.AssemblyFinder;
using CustomerNotifications.Application;
using TransactionalOutbox.EntityFrameworkCore;
using TransactionalOutbox.MassTransit;

namespace CustomerOnlineOrdersRegistrar
{
	public class Program
	{
		public static void Main(string[] args)
		{
			CreateHostBuilder(args).Build().Run();
		}

		public static IHostBuilder CreateHostBuilder(string[] args) =>
			Host.CreateDefaultBuilder(args)
				.UseServiceProviderFactory(new AutofacServiceProviderFactory())
				.ConfigureLogging((ctx, builder) =>
				{
					builder.AddNLog();
					builder.AddConfiguration(ctx.Configuration.GetSection("NLog"));
				})
				.ConfigureServices((hostContext, services) =>
				{
					services.AddMappingAssemblies(
							typeof(UserBaseMap).Assembly,
							typeof(AssemblyFinder).Assembly,
							typeof(Bank).Assembly,
							typeof(HistoryMain).Assembly,
							typeof(TypeOfEntity).Assembly,
							typeof(Attachment).Assembly,
							typeof(EmployeeWithLoginMap).Assembly,
							typeof(Vodovoz.Settings.Database.AssemblyFinder).Assembly
						)
						.AddDatabaseConnection()
						.AddCore()
						.AddTrackedUoW()
						.AddOrderTrackerFor1c()
						.AddBusiness(hostContext.Configuration)
						.AddDriverApiNotificationsSenders()
						.AddInfrastructure()
						.AddVersion3()
						.AddVersion4()
						.AddVersion5()
						.AddVersion6()
						.AddVersion7()
						.AddCoreApplicationOrderServices()
						.AddCoreDataRepositories()
						.AddOsrm()
						.AddMindbox(hostContext.Configuration)

						.AddScoped<IRouteListService, RouteListService>()
						.AddScoped<IRouteListSpecialConditionsService, RouteListSpecialConditionsService>()
						.AddScoped<IOnlineOrderFactoryV3, OnlineOrderFactoryV3>()
						.AddScoped<IOnlineOrderFactoryV4, OnlineOrderFactoryV4>()
						.AddScoped<IOnlineOrderFactoryV5, OnlineOrderFactoryV5>()
						.AddScoped<IOnlineOrderFactoryV6, OnlineOrderFactoryV6>()
						.AddScoped<V7.Factories.IOnlineOrderFactory, V7.Factories.OnlineOrderFactory>()
						.AddScoped<V8.Factories.IOnlineOrderFactory, V8.Factories.OnlineOrderFactory>()

						.AddMessageTransportSettings()
						.AddMassTransit(busConf =>
						{
							// Версия 3 не используется на проде, оставлена для совместимости
							//busConf.AddConsumer<V3.Consumers.OnlineOrderRegisteredConsumer, V3.Consumers.OnlineOrderRegisteredConsumerDefinition>();
							busConf.AddConsumer<V4.Consumers.CreatingOnlineOrderConsumer, V4.Consumers.CreatingOnlineOrderConsumerDefinition>();
							busConf.AddConsumer<V5.Consumers.CreatingOnlineOrderConsumer, V5.Consumers.CreatingOnlineOrderConsumerDefinition>();
							busConf.AddConsumer<V6.Consumers.CreatingOnlineOrderConsumer, V6.Consumers.CreatingOnlineOrderConsumerDefinition>();
							busConf.AddConsumer<V7.Consumers.CreatingOnlineOrderConsumer, V7.Consumers.CreatingOnlineOrderConsumerDefinition>();
							busConf.AddConsumer<V8.Consumers.CreatingOnlineOrderConsumer, V8.Consumers.CreatingOnlineOrderConsumerDefinition>();
							// Outbox MassTransit (vhost online_orders, таблицы online_orders_*).
							// Повторную доставку отсекает уникальный ключ заказа, ответ уходит после коммита заказа
							busConf.AddVodovozOutbox(OutboxBusNames.OnlineOrders);
							busConf.ConfigureRabbitMq();
						})

						.AddScoped<INotificationPublisher<CustomerNotificationDomainEvent>, NotificationPublisher<CustomerNotificationDomainEvent, CustomerNotificationIntegrationEvent>>()
						.AddScoped<IIntegrationEventBuilder<CustomerNotificationDomainEvent, CustomerNotificationIntegrationEvent>, CustomerNotificationsIntegrationEventBuilder>()
						.AddCustomerNotificationsSettingsProvider()
						.AddNotificationBusNotHosted()
						;

					services.AddStaticScopeForEntity();
					services.AddStaticHistoryTracker();
				});
	}
}
