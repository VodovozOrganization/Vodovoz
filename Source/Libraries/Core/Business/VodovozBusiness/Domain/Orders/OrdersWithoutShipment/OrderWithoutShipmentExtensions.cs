using System.Linq;
using Vodovoz.Core.Domain.Contacts;
using Vodovoz.Domain.Contacts;

namespace Vodovoz.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Расширения счета без отгрузки
	/// </summary>
	public static class OrderWithoutShipmentExtensions
	{
		/// <summary>
		/// Адрес электронной почты клиента для отправки счетов
		/// </summary>
		/// <param name="orderWithoutShipment">Счет без отгрузки</param>
		/// <returns>Адрес для счетов или адрес без типа, null - адреса нет</returns>
		public static Email GetEmailAddressForBill(this IOrderWithoutShipment orderWithoutShipment)
		{
			return orderWithoutShipment.Client?.Emails
				.FirstOrDefault(x => (x.EmailType?.EmailPurpose == EmailPurpose.ForBills) || x.EmailType == null);
		}
	}
}
