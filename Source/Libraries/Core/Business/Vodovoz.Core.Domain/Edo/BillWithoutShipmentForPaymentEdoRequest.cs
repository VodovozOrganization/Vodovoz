using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Неформализованная заявка на отправку счета без отгрузки на постоплату по ЭДО
	/// </summary>
	public class BillWithoutShipmentForPaymentEdoRequest : InformalEdoRequest
	{
		private OrderWithoutShipmentForPaymentEntity _orderWithoutShipmentForPayment;

		/// <summary>
		/// Отправляемый счет без отгрузки на постоплату
		/// </summary>
		[Display(Name = "Счет без отгрузки на постоплату")]
		public virtual OrderWithoutShipmentForPaymentEntity OrderWithoutShipmentForPayment
		{
			get => _orderWithoutShipmentForPayment;
			set => SetField(ref _orderWithoutShipmentForPayment, value);
		}

		/// <inheritdoc/>
		public override InformalEdoRequestType Type => InformalEdoRequestType.BillWithoutShipmentForPayment;

		/// <inheritdoc/>
		public override OrderDocumentType? TargetDocumentType => OrderDocumentType.BillWSForPayment;
	}
}
