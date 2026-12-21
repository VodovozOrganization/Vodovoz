using Edo.Admin;
using Edo.Common;
using Edo.Documents.Services;
using Edo.Problems;
using Edo.Transport;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QS.DomainModel.UoW;
using System;
using System.Reflection;
using Edo.Documents.Consumers.Fault;
using Edo.Transport.Factories;
using TrueMark.Codes.Pool;

namespace Edo.Documents
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddEdoDocumentsServices(this IServiceCollection services)
		{
			services.TryAddScoped<IUnitOfWork>(sp => sp.GetService<IUnitOfWorkFactory>().CreateWithoutRoot());

			services.TryAddScoped<IUpdDocumentBuilder, UpdDocumentBuilder>();
			services.TryAddScoped<IUpdTransportCodeService, UpdTransportCodeService>();
			services.TryAddScoped<IEdoBillDocumentBuilder, EdoBillDocumentBuilder>();
			services.TryAddScoped<IEdoBillDocumentComparer, EdoBillDocumentComparer>();

			services.TryAddScoped<DocumentEdoTaskHandler>();
			services.TryAddScoped<ForOwnNeedDocumentEdoTaskHandler>();
			services.TryAddScoped<ForResaleDocumentEdoTaskHandler>();
			services.TryAddScoped<WithdrawalEdoRequestHandler>();

			services.AddEdo()
				.AddCodesPool()
				.AddEdoProblemRegistration()
				.AddEdoAdminServices()
				.AddFaultServices();
			
			return services;
		}

		/// <param name="configureBus">Дополнительная настройка шины в приложении, например outbox</param>
		public static IServiceCollection AddEdoDocuments(
			this IServiceCollection services,
			Action<IBusRegistrationConfigurator> configureBus = null)
		{
			services.AddEdoDocumentsServices();

			services.AddEdoMassTransit(configureBus: cfg =>
			{
				cfg.AddConsumers(x => !x.ToString().Contains("Fault"), Assembly.GetExecutingAssembly());
				cfg.AddConsumer<FaultDocumentTaskCreatedConsumer>();

				configureBus?.Invoke(cfg);
			});

			return services;
		}
		
		public static IServiceCollection AddFaultServices(this IServiceCollection services)
		{
			services
				.AddScoped<FaultTransferCompleteExceptionHandler>()
				.AddScoped<FaultDocumentTaskCreatedExceptionHandler>()
				.AddScoped<FaultOrderDocumentSentExceptionHandler>()
				.AddScoped<FaultOrderDocumentAcceptedExceptionHandler>()
				;
			
			services.TryAddScoped<IMassTransitExceptionInfoFactory, MassTransitExceptionInfoFactory>();

			return services;
		}
	}
}
