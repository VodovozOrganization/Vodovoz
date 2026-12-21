using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Тип неформализованной заявки ЭДО
	/// </summary>
	public enum InformalEdoRequestType
	{
		/// <summary>
		/// Документ заказа
		/// </summary>
		[Display(Name = "Документ заказа")]
		OrderDocument,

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
