using DriverApi.Notifications.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QS.Permissions;
using RevenueService.Client;
using Sms.Internal.Client;
using TrueMarkApi.Client;
using Vodovoz.Controllers;
using Vodovoz.Core.Application.Clients;
using Vodovoz.Core.Application.Clients.Services;
using Vodovoz.Core.Application.Complaints;
using Vodovoz.Core.Application.Contacts;
using Vodovoz.Core.Application.Converters;
using Vodovoz.Core.Application.Employees;
using Vodovoz.Core.Application.FastPayment;
using Vodovoz.Core.Application.FileStorage;
using Vodovoz.Core.Application.Goods;
using Vodovoz.Core.Application.Logistics;
using Vodovoz.Core.Application.Orders.Delivery;
using Vodovoz.Core.Application.Orders.Services;
using Vodovoz.Core.Application.Orders.Services.OrderCancellation;
using Vodovoz.Core.Application.Payments;
using Vodovoz.Core.Application.Payments.OnlinePayments;
using Vodovoz.Core.Application.Payments.OnlinePayments.Builders;
using Vodovoz.Core.Application.Payments.PaymentsByToken;
using Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging;
using Vodovoz.Core.Application.Payments.PaymentsByToken.Protection;
using Vodovoz.Core.Application.Receipts;
using Vodovoz.Core.Application.Sale;
using Vodovoz.Core.Application.Services.Subdivisions;
using Vodovoz.Core.Application.TrueMark;
using Vodovoz.Core.Application.Users;
using Vodovoz.Core.Application.Validators;
using Vodovoz.Core.Application.Warehouses;
using Vodovoz.Core.Domain.Interfaces.Orders;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Core.Domain.Sale.Converters;
using Vodovoz.Core.Domain.Users;
using Vodovoz.Core.Domain.Warehouses;
using Vodovoz.Domain.Service;
using Vodovoz.Factories;
using Vodovoz.Services;
using Vodovoz.Services.Logistics;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Orders.Delivery;
using VodovozBusiness.Domain.Payments;
using VodovozBusiness.Domain.Service;
using VodovozBusiness.Domain.Settings;
using VodovozBusiness.Employees;
using VodovozBusiness.Factories;
using VodovozBusiness.Models.TrueMark;
using VodovozBusiness.Services;
using VodovozBusiness.Services.Clients;
using VodovozBusiness.Services.Clients.DeliveryPoints;
using VodovozBusiness.Services.Logistics;
using VodovozBusiness.Services.Orders;
using VodovozBusiness.Services.Payments.PaymentsByToken;
using VodovozBusiness.Services.Receipts;
using VodovozBusiness.Services.Sale;
using VodovozBusiness.Services.Subdivisions;
using VodovozBusiness.Services.TrueMark;

namespace Vodovoz.Core.Application
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddCoreApplication(this IServiceCollection services) => services
			.AddCoreSecurityServices()
			.AddCoreApplicationServices()
			.ConfigureFileOptions()
			.AddRevenueServiceClient();

		public static IServiceCollection AddCoreSecurityServices(this IServiceCollection services) => services
			.AddScoped<IUserRoleService, UserRoleService>()
			.AddScoped<GrantsRoleParser>();

		public static IServiceCollection AddCoreApplicationServices(this IServiceCollection services)
		{
			services
				.AddScoped<ICounterpartyService, CounterpartyService>()
				.AddScoped<IRouteListService, RouteListService>()
				.AddScoped<IRouteListTransferService, RouteListTransferService>()
				.AddScoped<IRouteListSpecialConditionsService, RouteListSpecialConditionsService>()
				.AddScoped<IRouteListTransferService, RouteListTransferService>()
				.AddScoped<IRouteListSpecialConditionsService, RouteListSpecialConditionsService>()
				.AddScoped<IPhoneService, PhoneService>()
				.AddScoped<INomenclatureService, NomenclatureService>()
				.AddScoped<IComplaintService, ComplaintService>()
				.AddScoped<ISubdivisionPermissionsService, SubdivisionPermissionsService>()
				.AddScoped<ITrueMarkWaterCodeService, TrueMarkWaterCodeService>()
				.AddScoped<ITrueMarkCodesChecker, TrueMarkCodesChecker>()
				.AddScoped<ITrueMarkTransportCodeFactory, TrueMarkTransportCodeFactory>()
				.AddScoped<ITrueMarkWaterGroupCodeFactory, TrueMarkWaterGroupCodeFactory>()
				.AddScoped<ITrueMarkWaterIdentificationCodeFactory, TrueMarkWaterIdentificationCodeFactory>()
				.AddScoped<IWarehousePermissionService, WarehousePermissionService>()
				.AddScoped<IExternalApplicationUserService, ExternalApplicationUserService>()
				.AddScoped<ICounterpartyEdoAccountController, CounterpartyEdoAccountController>()
				.AddScoped<OurCodesChecker>()
				.AddScoped<OrderCancellationService>()
				.AddScoped<SelfdeliveryCancellationService>()
				.AddScoped<IExternalCounterpartyHandler, ExternalCounterpartyHandler>()
				.AddScoped<IDeliveryPointBuildingNumberHandler, DeliveryPointBuildingNumberHandler>()
				.AddScoped<IStagingTrueMarkCodeFactory, StagingTrueMarkCodeFactory>()
				.AddScoped<IPaymentByCardOnlineBuilderFactory, PaymentByCardOnlineBuilderFactory>()
				.AddScoped<PaymentsFromYookassaParser>()
				.AddScoped<CustomerCartWaterCounts>()
				.AddScoped<IOnlineCartDistrictRulesGetter, OnlineCartDistrictRulesGetter>()
				.AddScoped<IDeliveryRulesHandler, DeliveryRulesHandler>()
				.AddScoped<IDeliveryCostDataFactory, DeliveryCostDataFactory>()
				.AddTrueMarkApiClient()
				.AddCoreApplicationOrderServices()
				;

			services.TryAddScoped<IFastPaymentSender, FastPaymentSender>();
			services.TryAddScoped<SmsClientChannelFactory>();

			return services;
		}

		public static IServiceCollection AddCoreApplicationOrderServices(this IServiceCollection services) => services
			.AddScoped<IOrderService, OrderService>()
			.AddScoped<IPaymentService, PaymentService>()
			.AddCoreOrderServicesDependencies()
			.AddScoped<IClosingDeliveriesService, ClosingDeliveriesService>()
			;

		public static IServiceCollection AddCoreApplicationOrderAndPaymentByTokenServices(
			this IServiceCollection services,
			IConfiguration configuration) => services
			.AddScoped<IOrderService, OrderService>()
			.AddScoped<IPaymentService, PaymentService>()
			.AddScoped<IClosingDeliveriesService, ClosingDeliveriesService>()
			.AddCoreOrderServicesDependencies()
			.AddPaymentByTokenServices(configuration)
		;

		private static IServiceCollection AddCoreOrderServicesDependencies(this IServiceCollection services)
		{
			services
				.AddDeliveryPriceServices()
				.AddScoped<IOrderFromOnlineOrderCreator, OrderFromOnlineOrderCreator>()
				.AddScoped<IOnlineOrderValidatorCreator, OnlineOrderValidatorCreator>()
				.AddScoped<INewOrderSaleItemsFromPromoSetCreator, NewOrderSaleItemsFromPromoSetCreator>()
				.AddScoped<NewOnlineOrderValidator>()
				.AddScoped<OldOnlineOrderValidator>()
				.AddPriceCalculators()
				.AddScoped<IGoodsCountCalculator, GoodsCountCalculator>()
				.AddScoped<IFixedPriceGetter, FixedPriceGetter>()
				.AddScoped<IClientDeliveryPointsChecker, ClientDeliveryPointsChecker>()
				.AddScoped<IFreeLoaderChecker, FreeLoaderChecker>()
				.AddDriverApiNotificationsSenders()
				.AddScoped<IOrderOrganizationManager, OrderOrganizationManager>()
				.AddScoped<IOrderReceiptHandler, OrderReceiptHandler>()
				.AddTransient<IOrganizationForOrderFromSet, OrganizationForOrderFromSet>()
				.AddScoped<IOrganizationForOnlinePaymentService, OrganizationForOnlinePaymentService>()
				.AddOrderOrganizationHandlers()
				.AddScoped<IOrderContractUpdater, OrderContractUpdater>()
				.AddScoped<IOrderConfirmationService, OrderConfirmationService>()
				.AddScoped<IPartitioningOrderService, PartitioningOrderService>()
				.AddScoped<IUnPaidOnlineOrderHandler, UnPaidOnlineOrderHandler>()
				.AddScoped<IPendingAutoOrderSettingsOnlineOrderHandler, PendingAutoOrderSettingsOnlineOrderHandler>()
				.AddScoped<ICustomerOrderTransferService, CustomerOrderTransferService>()
				.AddScoped<IOrderOnlinePaymentAcceptanceHandler, OrderOnlinePaymentAcceptanceHandler>()
				.AddSaleHandlers()
				.AddDiscountControllers()
				.AddScoped<IAddPromoSetValidatorFactory, AddPromoSetValidatorFactory>()
				.AddScoped<OrderAddPromoSetValidatorFactory>()
				.AddScoped<IAddNomenclatureToSaleValidatorFactory, AddNomenclatureToSaleValidatorFactory>()
				.AddScoped<OrderAddNomenclatureToSaleValidatorFactory>()
				.AddScoped<IDeliveryScheduleChecker, DeliveryScheduleChecker>()
				.AddScoped<IOnlineOrderStateHandler, OnlineOrderStateHandler>()
				.AddScoped<IOnlineOrderFactory, OnlineOrderFactory>()
				.AddScoped<IOrderLogisticsRequirementsHandler, OrderLogisticsRequirementsHandler>()
				.AddTemplateServices()
				.TryAddScoped(sp => PermissionsSettings.CurrentPermissionService)
				;

			return services;
		}

		private static IServiceCollection AddDiscountControllers(this IServiceCollection services)
		{
			services.TryAddScoped<IOrderDiscountsController, OrderDiscountsController>();
			services.TryAddScoped<ISaleDiscountController, SaleDiscountController>();
			services.TryAddScoped<IDiscountController, DiscountController>();
			
			return services;
		}
		
		private static IServiceCollection AddPriceCalculators(this IServiceCollection services)
		{
			services
				.AddScoped<IGoodsPriceCalculator, GoodsPriceCalculator>()
				.AddScoped<ITemplateItemPriceCalculator, TemplateItemPriceCalculator>()
				.AddScoped<TemplatePromoSetPriceCalculator>()
				.AddScoped<TemplateFreeRentPackagePriceCalculator>()
				;
			
			return services;
		}
		
		private static IServiceCollection AddDeliveryPriceServices(this IServiceCollection services)
		{
			services
				.AddScoped<IDeliveryPriceGetter<OnlineOrderDeliveryPriceContext>, OnlineOrderDeliveryPriceGetter>()
				.AddScoped<IDeliveryPriceGetter<OrderDeliveryPriceContext>, OrderDeliveryPriceGetter>()
				.AddScoped<IDeliveryPriceGetter<OnlineOrderTemplateDeliveryPriceContext>, OnlineOrderTemplateDeliveryPriceGetter>()
				.AddScoped<IDeliveryPriceService, DeliveryPriceService>()
				;
			
			return services;
		}
		
		private static IServiceCollection AddSaleHandlers(this IServiceCollection services)
		{
			services.TryAddScoped<ISaleHandler, SaleWithTaxHandler>();
			services.TryAddScoped<IOrderSaleHandler, OrderSaleHandler>();
			services.TryAddScoped<OrderSaleItemHandler>();
			services.TryAddScoped<SaleItemWithTaxHandler>();
			services.TryAddScoped<TemplateSaleItemHandler>();
			services.TryAddScoped<ITemplateSaleHandler, TemplateSaleHandler>();
			services.TryAddScoped<ISaleItemTaxHandler, SaleItemTaxHandler>();
			services.TryAddScoped<IVatRateProvider, VatRateFromDbProvider>();
			
			return services;
		}

		private static IServiceCollection AddOrderOrganizationHandlers(this IServiceCollection services)
		{
			services
				.AddTransient<OrderOurOrganizationForOrderHandler>()
				.AddTransient<ContractOrganizationForOrderHandler>()
				.AddTransient<OrganizationByOrderAuthorHandler>()
				.AddTransient<OrganizationByOrderContentForOrderHandler>()
				.AddTransient<OrganizationByPaymentTypeForOrderHandler>()
				.AddTransient<OrganizationForDeliveryOrderByPaymentTypeHandler>()
				.AddTransient<OrganizationForSelfDeliveryOrderByPaymentTypeHandler>()
				.AddTransient<OrganizationFromClientForOrderHandler>()
				;
			
			return services;
		}

		private static IServiceCollection AddTemplateServices(this IServiceCollection services)
		{
			services
				.AddScoped<ITemplateNextDeliveryDateGenerator, TemplateNextDeliveryDateGenerator>()
				.AddScoped<IOnlineOrderTemplateStatusHandler, OnlineOrderTemplateStatusHandler>()
				.AddScoped<ITemplateLogisticsRequirementsHandler, TemplateLogisticsRequirementsHandler>()
				.AddScoped<IOnlineOrdersFromTemplatesCreator, OnlineOrdersFromTemplatesCreator>()
				.AddScoped<IRepeatEveryWeeksConverter, RepeatEveryWeeksConverter>()
				.AddScoped<IDayOfMonthConverter, DayOfMonthConverter>()
				.AddScoped<OnlineOrderTemplateStateKey>()
				.AddScoped<IOnlineOrderTemplatePriceUpdater, OnlineOrderTemplatePriceUpdater>()
				.AddScoped<IOnlineOrderChargePreparer, OnlineOrderChargePreparer>()
				.AddScoped<IPaymentByTokenOrganizationResolver, PaymentByTokenOrganizationResolver>()
				.AddTemplateDiscrepancyServices()
				;
			
			return services;
		}
		
		private static IServiceCollection AddPaymentByTokenServices(this IServiceCollection services, IConfiguration configuration)
		{
			services
				.AddScoped<IPaymentByTokenDataValidator, PaymentByTokenDataValidator>()
				.AddScoped<IPaymentByTokenBindingService, PaymentByTokenBindingService>()
				.AddScoped<IPaymentByTokenChargeService, PaymentByTokenChargeService>()
				.AddScoped<IPaymentByTokenDeclineResolver, PaymentByTokenDeclineResolver>()
				.AddScoped<IAutoOrderChargeScheduleSelector, AutoOrderChargeScheduleSelector>()
				.AddScoped<IPaymentByTokenChargeSuccessHandler, PaymentByTokenChargeSuccessHandler>()
				.AddScoped<IPaymentByTokenChargeProcessor, PaymentByTokenChargeProcessor>()
				.AddScoped<IManualPaymentByTokenChargeService, ManualPaymentByTokenChargeService>()
				.AddTokenProtection(configuration)
				;
			
			return services;
		}
		
		private static IServiceCollection AddTemplateDiscrepancyServices(this IServiceCollection services)
		{
			services
				.AddScoped<IOnlineOrderTemplateDiscrepancyHandler, OnlineOrderTemplateDiscrepancyHandler>()
				.AddScoped<IOnlineOrderTemplateSaleItemsDiscrepancyHandler, OnlineOrderTemplateSaleItemsDiscrepancyHandler>()
				.AddScoped<IOnlineOrderTemplatePromoSetsDiscrepancyHandler, OnlineOrderTemplatePromoSetsDiscrepancyHandler>()
				.AddScoped<IOnlineOrderTemplateFreeRentPackagesDiscrepancyHandler, OnlineOrderTemplateFreeRentPackagesDiscrepancyHandler>()
				;
			
			return services;
		}

		private static IServiceCollection ConfigureFileOptions(this IServiceCollection services)
			=> services.Configure<FileSecurityOptions>(options =>
			{
				options.RestrictedToOpenExtensions = new string[]
				{
					".exe",
					".cmd",
					".bat",
					".jar",
					".ps1"
				};
			});
	}
}
