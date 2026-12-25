using System;
using Autofac.Extensions.DependencyInjection;
using CustomerNotificationsWorker.Config;
using CustomerNotificationsWorker.Web;
using MassTransit;
using MessageTransport.MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NLog.Extensions.Logging;
using QS.Project.Core;
using RabbitMQ.EmailSending.Contracts;
using RabbitMQ.MailSending;
using Vodovoz.Core.Data.NHibernate;
using Vodovoz.Core.Data.NHibernate.Mappings;
using Vodovoz.Infrastructure.Persistance;

namespace CustomerNotificationsWorker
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
					builder.AddNLog(ctx.Configuration.GetSection("NLog"));
				})
				.ConfigureWebHostDefaults(webBuilder => webBuilder.UseStartup<Startup>())
				.ConfigureServices((hostContext, services) =>
				{
					services.AddMassTransit(x =>
					{
						x.AddConsumer<CustomerNotificationsConsumer, CustomerNotificationsConsumerDefinition>();

						x.AddRequestClient<SendEmailMessage>(
							new Uri("exchange:email.send_message.publish"));

						x.ConfigureRabbitMq(
							services,
							hostContext.Configuration,
							"NotificationTransportSettings",
							(rabbitMq, context) => rabbitMq.AddSendEmailMessageTopology(context));
					});

					services.Configure<NotifierOptions>(hostContext.Configuration.GetSection(NotifierOptions.Path));

					services.AddHttpClient();

					services
						.AddMappingAssemblies(
							typeof(QS.Project.HibernateMapping.UserBaseMap).Assembly,
							typeof(Vodovoz.Data.NHibernate.AssemblyFinder).Assembly,
							typeof(QS.Banks.Domain.Bank).Assembly,
							typeof(QS.HistoryLog.HistoryMain).Assembly,
							typeof(QS.Project.Domain.TypeOfEntity).Assembly,
							typeof(QS.Attachments.Domain.Attachment).Assembly,
							typeof(EmployeeWithLoginMap).Assembly
						)
						.AddDatabaseConnection()
						.AddCore()
						.AddInfrastructure()
						.AddTrackedUoW();

					Vodovoz.Data.NHibernate.DependencyInjection.AddStaticScopeForEntity(services);
				});
	}
}
