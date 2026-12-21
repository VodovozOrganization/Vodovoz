using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo.Bills
{
	/// <summary>
	/// Тип счета в данных отправленного счета ЭДО
	/// </summary>
	public enum EdoBillDocumentType
	{
		/// <summary>
		/// Счет заказа
		/// </summary>
		[Display(Name = "Счет")]
		Bill,

		/// <summary>
		/// Особый счет заказа
		/// </summary>
		[Display(Name = "Особый счет")]
		SpecialBill,

		/// <summary>
		/// Счет без отгрузки на долг
		/// </summary>
		[Display(Name = "Счет без отгрузки на долг")]
		BillWithoutShipmentForDebt,

		/// <summary>
		/// Счет без отгрузки на предоплату
		/// </summary>
		[Display(Name = "Счет без отгрузки на предоплату")]
		BillWithoutShipmentForAdvancePayment,

		/// <summary>
		/// Счет без отгрузки на постоплату
		/// </summary>
		[Display(Name = "Счет без отгрузки на постоплату")]
		BillWithoutShipmentForPayment
	}
}
