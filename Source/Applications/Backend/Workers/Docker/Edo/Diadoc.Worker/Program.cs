using System;
using System.Text;
using Autofac.Extensions.DependencyInjection;
using DiadocApi.Sdk;
using DiadocApi.Sdk.Auth;
using DiadocApi.CryptoPro;
using DiadocApi.Services;
using Edo.Diadoc.Worker.Consumers;
using Edo.Docflow;
using Edo.Problems;
using Edo.Transport;
using MassTransit;
using MessageTransport;
using Edo.Diadoc.Worker.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QS.Project.Core;
using QS.Project.Domain;
using QS.Project.HibernateMapping;
using QS.Project.Services;
using Vodovoz.Core.Data.NHibernate;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Infrastructure;
using Vodovoz.Infrastructure.Persistance;

namespace Edo.Diadoc.Worker
{
	public class Program
	{
		public static void Main(string[] args)
		{
			Console.OutputEncoding = Encoding.UTF8;
			CreateHostBuilder(args).Build().Run();
		}

		public static IHostBuilder CreateHostBuilder(string[] args) =>
			Host.CreateDefaultBuilder(args)
				.UseServiceProviderFactory(new AutofacServiceProviderFactory())
				.ConfigureServices((hostContext, services) =>
				{
					services
						.AddMappingAssemblies(
							typeof(QS.Project.HibernateMapping.UserBaseMap).Assembly,
							typeof(QS.Banks.Domain.Bank).Assembly,
							typeof(QS.HistoryLog.HistoryMain).Assembly,
							typeof(QS.Project.Domain.TypeOfEntity).Assembly,
							typeof(Vodovoz.Core.Data.NHibernate.AssemblyFinder).Assembly,
							typeof(QS.BusinessCommon.HMap.MeasurementUnitsMap).Assembly)
						.AddDatabaseConnection()
						.AddNHibernateConventions()
						.AddCoreDataRepositories()
						.AddCore()
						.AddTrackedUoW()
						.AddDiadocCryptoProCrypt(hostContext.Configuration)
						.AddSingleton<IDiadocRefreshTokenStore, DbDiadocRefreshTokenStore>()
						.AddDiadocSdk(hostContext.Configuration)
						.AddScoped<DiadocUpdPreparationService>()
						.AddScoped<DiadocRecipientBoxResolver>()
						.AddScoped<DocflowStatusUpdateHandler>()
						.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>))
						.AddHostedService<DiadocTokenKeepAliveService>()
						.AddEdoProblemRegistration()
						.AddMessageTransportSettings()
						.AddEdoMassTransit(configureBus: bus =>
						{
							bus.AddConsumer<DiadocDocflowSendEventConsumer>();
							bus.AddConsumer<DiadocDocflowInformalDocumentSendEventConsumer>();
							bus.AddConsumer<DiadocDocflowUpdatedEventConsumer>();
							bus.AddConsumer<DiadocDocumentSendingFailedEventConsumer>();
							bus.AddConsumer<DiadocDocflowRevocationEventConsumer>();
							bus.AddConsumer<DiadocDocflowReceiptEventConsumer>();
						})
						.AddHostedService<DiadocDocflowUpdaterService>()
						.AddHostedService<DiadocCounteragentUpdaterService>()
						.AddHostedService<DiadocDocumentSenderService>();
				});
	}
}
