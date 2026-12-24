using System;
using System.Collections.Generic;
using QS.DomainModel.UoW;
using VodovozBusiness.Models.Orders;
using VodovozBusiness.Services.Orders;

namespace Vodovoz.Core.Application.Orders.Services
{
	/// <summary>
	/// Обработчик для подбора организации через которую работает клиент
	/// </summary>
	public class OrganizationFromClientForOrderHandler : OrganizationForOrderHandler
	{
		public override IEnumerable<PartOrderWithGoods> SplitOrderByOrganizations(
			IUnitOfWork uow,
			TimeSpan requestTime,
			OrderOrganizationChoice organizationChoice)
		{
			if(organizationChoice.ClientWorksThroughOrganization != null)
			{
				// Для сохранённого чекового заказа с уже подобранной кассовой организацией не позволяем
				// безкассовой настройке клиента откатить договор обратно, но для новых заказов и смены клиента
				// в ДВ сохраняем прежний приоритет, чтобы валидация показала ошибку оператору
				var shouldKeepExistingCashBoxOrganization =
					organizationChoice.OrderId != 0
					&& organizationChoice.IsSendingReceiptExpected
					&& !organizationChoice.ClientWorksThroughOrganization.CashBoxId.HasValue
					&& organizationChoice.Contract != null
					&& organizationChoice.Contract.Counterparty?.Id == organizationChoice.ClientId
					&& organizationChoice.CurrentOrderOrganization != null
					&& organizationChoice.CurrentOrderOrganization.CashBoxId.HasValue;

				if(!shouldKeepExistingCashBoxOrganization)
				{
					return new List<PartOrderWithGoods>
					{
						new PartOrderWithGoods(organizationChoice.ClientWorksThroughOrganization)
					};
				}
			}
			
			return base.SplitOrderByOrganizations(uow, requestTime, organizationChoice);
		}
	}
}
