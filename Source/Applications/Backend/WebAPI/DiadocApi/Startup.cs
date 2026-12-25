using System;
using System.IO;
using System.Reflection;
using DiadocApi.Sdk;
using DiadocApi.Sdk.Auth;
using DiadocApi.Services;
using DiadocApi.CryptoPro;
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
			services.AddSwaggerGen(options =>
			{
				options.CustomSchemaIds(type => type.FullName);

				var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
				var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);

				if(File.Exists(xmlPath))
				{
					options.IncludeXmlComments(xmlPath);
				}
			});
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
			services.AddSingleton<IDiadocRefreshTokenStore, DbDiadocRefreshTokenStore>();
			services.AddDiadocSdk(Configuration);
			services.AddHostedService<DiadocTokenKeepAliveService>();
		}

		public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
		{
			if(env.IsDevelopment())
			{
				app.UseDeveloperExceptionPage();
			}

			if(env.IsDevelopment() || Configuration.GetValue<bool>("Swagger:Enabled"))
			{
				app.UseSwagger();
				app.UseSwaggerUI();
			}

			app.UseRouting();
			app.UseEndpoints(endpoints => endpoints.MapControllers());
		}
	}
}
