using System;
using Edo.Common;
using Edo.InformalOrderDocuments.Factories;
using Edo.InformalOrderDocuments.Handlers;
using Edo.Problems;
using Edo.Transport;
using EdoService.Library.Services;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MySqlConnector;
using QS.DomainModel.UoW;
using System.Reflection;
using Vodovoz.Core.Domain.Controllers;

namespace Edo.InformalOrderDocuments
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddInformalOrderDocumentEdoServices(this IServiceCollection services)
		{
			services.TryAddScoped(sp => sp.GetService<IUnitOfWorkFactory>().CreateWithoutRoot());

			services.AddEdo();
			// OrderDocumentEdoTaskHandler регистрирует проблемы задач
			services.AddEdoProblemRegistration();

			services.AddScoped<IInformalOrderDocumentHandlerFactory, InformalOrderDocumentHandlerFactory>();
			services.AddScoped<IInformalOrderDocumentFileDataFactory, InformalOrderDocumentFileDataFactory>();
			services.AddScoped<IInformalOrderDocumentHandler, EquipmentTransferDocumentHandler>();
			services.TryAddScoped<IBillEdoDocumentFactory, BillEdoDocumentFactory>();
			services.TryAddScoped<IBillEdoDocumentInfoFactory, BillEdoDocumentInfoFactory>();
			services.TryAddScoped<ICounterpartyEdoAccountEntityController, CounterpartyEdoAccountEntityController>();
			services.AddScoped<OrderDocumentEdoTaskHandler>();
			services.TryAddScoped<IPrintableDocumentSaver>(sp =>
			{
				var connectionStringBuilder = sp.GetRequiredService<MySqlConnectionStringBuilder>();
				return new PrintableDocumentSaver(connectionStringBuilder);
			});

			return services;
		}

		public static IServiceCollection AddInformalOrderDocumentEdo(
			this IServiceCollection services,
			Action<IBusRegistrationConfigurator> configureBus = null)
		{
			services.AddInformalOrderDocumentEdoServices();

			services.AddEdoMassTransit(
				configureRabbit: (context, rabbitCfg) =>
				{
					// Обязателен, не отключать не сделав отправку сообщений после коммита
					rabbitCfg.UseInMemoryOutbox();
				},
				configureBus: cfg =>
				{
					cfg.AddConsumers(x => !x.ToString().Contains("Fault"), Assembly.GetExecutingAssembly());

					configureBus?.Invoke(cfg);
				}
			);

			return services;
		}
	}
}
