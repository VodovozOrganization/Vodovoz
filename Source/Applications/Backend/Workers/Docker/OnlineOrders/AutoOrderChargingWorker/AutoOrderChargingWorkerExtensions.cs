using System.Text.Json;
using System.Text.Json.Serialization;
using AutoOrderChargingWorker.Config;
using CloudPaymentsApi.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Osrm;
using QS.DomainModel.UoW;
using ResourceLocker.Library;
using Vodovoz.Core.Application;
using Vodovoz.Core.Application.Payments.PaymentsByToken.Protection;
using Vodovoz.Core.Data.NHibernate;

namespace AutoOrderChargingWorker
{
	public static class AutoOrderChargingWorkerExtensions
	{
		public static IServiceCollection AddDependenciesGroup(this IServiceCollection services, IConfiguration config)
		{
			services
				.AddConfig(config)
				.AddScoped(sp => sp.GetService<IUnitOfWorkFactory>().CreateWithoutRoot("Автосписание по автозаказам"))
				.AddHostedService<AutoOrderChargingWorker>()
				.AddTokenProtection(config)
				.AddOsrm()
				
				.AddSingleton(sp => new JsonSerializerOptions
				{
					WriteIndented = false,
					DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
				})

				// Уведомления клиентов (пуши FirstUnsuccessfulChargeAttempt / UnableProcessPaymentForAutoOrder / OrderPaid)
				.AddCustomerNotificationsWithSmsFallback()

				// TODO-5904 [DevOps]: заменить на AddGarnetResourceLockerFactory + AddVodovozDesktopGarnetRedisConnection,
				// когда для бэкенд-контура будет предоставлен Garnet/Redis (IConnectionMultiplexer + IGarnetSettings.ConnectionString)
				.AddGarnetResourceLockerFactoryMock()
				.AddCloudPaymentsApiClient(config)
				
				.AddCoreApplicationOrderAndPaymentByTokenServices(config)
				.AddCoreDataRepositories()
				;

			return services;
		}

		private static IServiceCollection AddConfig(this IServiceCollection services, IConfiguration config)
		{
			services.Configure<AutoOrderChargingWorkerOptions>(config.GetSection(AutoOrderChargingWorkerOptions.Path));

			return services;
		}
	}
}
