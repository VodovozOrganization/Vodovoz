using System;
using System.Collections.Generic;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;
using Vodovoz.Domain.Organizations;

namespace EmailDebtNotificationWorker.DTO
{
	/// <summary>
	/// Информация о счете без отгрузки на долг для уведомления о задолженности
	/// </summary>
	public class OrderWithoutShipmentForDebtNotificationInfo
	{
		/// <summary>
		/// Счёт без отгрузки на долг
		/// </summary>
		public OrderWithoutShipmentForDebt OrderWithoutShipmentForDebt { get; set; }

		/// <summary>
		/// Организация, перед которой задолженность
		/// </summary>
		public Organization DebtOrganization { get; set; }

		/// <summary>
		/// Id заказов с задолженностью
		/// </summary>
		public IEnumerable<int> OrderIds { get; set; }

		/// <summary>
		/// Дни просроченной задолженности
		/// </summary>
		public int OverdueDebtDays { get; set; }

		/// <summary>
		/// Дата самого старого заказа с задолженностью
		/// </summary>
		public DateTime OldestDebtOrderDate { get; set; }
	}
}
