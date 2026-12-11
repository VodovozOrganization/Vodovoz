using Edo.Admin;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using Edo.Transport;
using EdoService.Library.Converters;
using EdoService.Library.Factories;
using EdoService.Library.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vodovoz.Core.Domain.Controllers;

namespace EdoService.Library
{
	public static class DependencyGroup
	{
		public static IServiceCollection AddEdoServicesLibrary(this IServiceCollection services)
		{
			services
				.AddEdoAdminServices()
				.AddScoped<IEdoService, EdoService>()
				.AddScoped<IEdoLogger, EdoLogger>()
				.AddScoped<IContactListService, ContactListService>()
				.AddScoped<IAuthorizationService, TaxcomAuthorizationService>()
				.AddScoped<IContactStateConverter, ContactStateConverter>()
				.AddScoped<IInformalEdoRequestFactory, EquipmentTransferEdoRequestFactory>()
				.AddScoped<IBillEdoRequestSender, BillEdoRequestSender>()
				.AddScoped<IBillEdoDocumentFactory, BillEdoDocumentFactory>()
				.AddScoped<IBillEdoDocumentInfoFactory, BillEdoDocumentInfoFactory>()
				.AddScoped<EdoTaskCustomSourcesPersister>()
				.AddScoped<EdoTaskExceptionSourcesPersister>()
				.AddScoped<EdoProblemRegistrar>()
				.TryAddScoped<ICounterpartyEdoAccountEntityController, CounterpartyEdoAccountEntityController>()
				;

			services.TryAddScoped<IOrderEdoTaskCreatedEventPublisher, OrderEdoTaskCreatedEventPublisher>();

			return services;
		}
	}
}
