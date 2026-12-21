using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Неформализованная заявка на отправку счета без отгрузки на предоплату по ЭДО
	/// </summary>
	public class BillWithoutShipmentForAdvancePaymentEdoRequest : InformalEdoRequest
	{
		private OrderWithoutShipmentForAdvancePaymentEntity _orderWithoutShipmentForAdvancePayment;

		/// <summary>
		/// Отправляемый счет без отгрузки на предоплату
		/// </summary>
		[Display(Name = "Счет без отгрузки на предоплату")]
		public virtual OrderWithoutShipmentForAdvancePaymentEntity OrderWithoutShipmentForAdvancePayment
		{
			get => _orderWithoutShipmentForAdvancePayment;
			set => SetField(ref _orderWithoutShipmentForAdvancePayment, value);
		}

		/// <inheritdoc/>
		public override InformalEdoRequestType Type => InformalEdoRequestType.BillWithoutShipmentForAdvancePayment;

		/// <inheritdoc/>
		public override OrderDocumentType? TargetDocumentType => OrderDocumentType.BillWSForAdvancePayment;
	}
}
