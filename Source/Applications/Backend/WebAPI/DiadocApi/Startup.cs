using DiadocApi.Sdk;
using DiadocApi.CryptoPro;
using DiadocApi.Consumers;
using Edo.Transport;
using Edo.Problems;
using MassTransit;
using MessageTransport;
using QS.Project.Core;
using QS.Project.Domain;
using QS.Project.HibernateMapping;
using QS.Project.Services;
using Vodovoz.Core.Data.NHibernate;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Infrastructure;
using Vodovoz.Infrastructure.Persistance;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DiadocApi
{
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
				.AddTrackedUoW();
			services.AddDiadocCryptoProCrypt(Configuration);
			services.AddDiadocSdk(Configuration);
			services.AddScoped<Services.DiadocUpdPreparationService>();
			services.AddScoped<Services.DiadocRecipientBoxResolver>();
			services.AddEdoProblemRegistration();
			services.AddMessageTransportSettings();
			services.AddEdoMassTransit(configureBus: bus =>
			{
				bus.AddConsumer<DiadocDocflowSendEventConsumer>();
				bus.AddConsumer<DiadocDocflowInformalDocumentSendEventConsumer>();
				bus.AddConsumer<DiadocDocflowUpdatedEventConsumer>();
			});
		}

		public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
		{
			if(env.IsDevelopment())
			{
				app.UseDeveloperExceptionPage();
			}

			app.UseRouting();
			app.UseEndpoints(endpoints => endpoints.MapControllers());
		}
	}
}
