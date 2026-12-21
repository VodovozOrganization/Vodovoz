using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Неформализованная заявка на отправку счета без отгрузки на долг по ЭДО
	/// </summary>
	public class BillWithoutShipmentForDebtEdoRequest : InformalEdoRequest
	{
		private OrderWithoutShipmentForDebtEntity _orderWithoutShipmentForDebt;

		/// <summary>
		/// Отправляемый счет без отгрузки на долг
		/// </summary>
		[Display(Name = "Счет без отгрузки на долг")]
		public virtual OrderWithoutShipmentForDebtEntity OrderWithoutShipmentForDebt
		{
			get => _orderWithoutShipmentForDebt;
			set => SetField(ref _orderWithoutShipmentForDebt, value);
		}

		/// <inheritdoc/>
		public override InformalEdoRequestType Type => InformalEdoRequestType.BillWithoutShipmentForDebt;

		/// <inheritdoc/>
		public override OrderDocumentType? TargetDocumentType => OrderDocumentType.BillWSForDebt;
	}
}
