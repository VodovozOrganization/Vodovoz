using AutoOrderChargingWorker.Config;
using CustomerNotifications.Application.Builders;
using CustomerNotifications.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using ResourceLocker.Library;
using TransactionalOutbox.Abstractions;

namespace AutoOrderChargingWorker
{
	public static class AutoOrderChargingWorkerExtensions
	{
		public static IServiceCollection AddConfig(this IServiceCollection services, IConfiguration config)
		{
			services.Configure<AutoOrderChargingWorkerOptions>(config.GetSection(AutoOrderChargingWorkerOptions.Path));

			return services;
		}

		public static IServiceCollection AddDependenciesGroup(this IServiceCollection services)
		{
			services
				.AddScoped(sp => sp.GetService<IUnitOfWorkFactory>().CreateWithoutRoot("Автосписание по автозаказам"))
				.AddHostedService<AutoOrderChargingWorker>()

				// Уведомления клиентов (пуши FirstUnsuccessfulChargeAttempt / UnableProcessPaymentForAutoOrder / OrderPaid)
				.AddCustomerNotificationsWithSmsFallback()

				// TODO-5904 [DevOps]: заменить на AddGarnetResourceLockerFactory + AddVodovozDesktopGarnetRedisConnection,
				// когда для бэкенд-контура будет предоставлен Garnet/Redis (IConnectionMultiplexer + IGarnetSettings.ConnectionString)
				.AddGarnetResourceLockerFactoryMock()
				;

			return services;
		}
	}
}
