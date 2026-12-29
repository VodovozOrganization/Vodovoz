using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Organizations;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Models.Orders;
using VodovozBusiness.Services.Payments.PaymentsByToken;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken
{
	/// <inheritdoc cref="IPaymentByTokenOrganizationResolver"/>
	public class PaymentByTokenOrganizationResolver : IPaymentByTokenOrganizationResolver
	{
		private readonly ILogger<PaymentByTokenOrganizationResolver> _logger;
		private readonly IOrderOrganizationManager _orderOrganizationManager;
		private readonly IOrderSettings _orderSettings;

		public PaymentByTokenOrganizationResolver(
			ILogger<PaymentByTokenOrganizationResolver> logger,
			IOrderOrganizationManager orderOrganizationManager,
			IOrderSettings orderSettings)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_orderOrganizationManager = orderOrganizationManager ?? throw new ArgumentNullException(nameof(orderOrganizationManager));
			_orderSettings = orderSettings ?? throw new ArgumentNullException(nameof(orderSettings));
		}

		/// <inheritdoc/>
		public Organization GetOrganizationForOnlineOrder(IUnitOfWork uow, OnlineOrder onlineOrder)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}
			
			var organizationChoice = OrderOrganizationChoice.Create(uow, _orderSettings, onlineOrder);
			organizationChoice.UpdatePaymentData(
				uow,
				_orderSettings,
				OnlineOrderPaymentType.PaidOnline,
				OnlinePaymentSource.FromMobileApp,
				OnlineOrderPaymentStatus.Paid,
				onlineOrder.Id);

			var parts = _orderOrganizationManager
				.SplitOrderByOrganizations(
					uow,
					AutoOrderChargingTime.MoscowNow.TimeOfDay,
					organizationChoice)
				.ToList();

			if(parts.Count == 0)
			{
				_logger.LogWarning(
					"Не удалось подобрать организацию для онлайн заказа {OnlineOrderId}: подбор вернул пусто",
					onlineOrder.Id);

				return null;
			}

			if(parts.Count > 1)
			{
				// перед списанием валидатор отклоняет заказы с товарами из нескольких организаций,
				// такого не ожидается - логируем на всякий случай
				_logger.LogWarning(
					"Подбор организаций онлайн заказа {OnlineOrderId} вернул {Count} частей, берём первую",
					onlineOrder.Id,
					parts.Count);
			}

			return parts[0].Organization;
		}
	}
}
