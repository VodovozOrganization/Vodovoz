using System;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Organizations;

namespace Vodovoz.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Счет без отгрузки
	/// </summary>
	public interface IOrderWithoutShipment
	{
		/// <summary>
		/// Дата создания
		/// </summary>
		DateTime? CreateDate { get; }

		/// <summary>
		/// Создатель счета
		/// </summary>
		Employee Author { get; }

		/// <summary>
		/// Клиент
		/// </summary>
		Counterparty Client { get; }

		/// <summary>
		/// Организация в счете
		/// </summary>
		Organization Organization { get; }
	}
}
