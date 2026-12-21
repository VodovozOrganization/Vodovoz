using QS.DomainModel.Entity;
using QS.DomainModel.Entity.EntityPermissions;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using QS.Report;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Счет без отгрузки на предоплату
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "счета без отгрузки на предоплату",
		Nominative = "счет без отгрузки на предоплату",
		Prepositional = "счете без отгрузки на предоплату",
		PrepositionalPlural = "счетах без отгрузки на предоплату")]
	[EntityPermission]
	[HistoryTrace]
	public class OrderWithoutShipmentForAdvancePaymentEntity : OrderWithoutShipmentEntityBase
	{
		private IObservableList<OrderWithoutShipmentForAdvancePaymentItemEntity> _orderWithoutDeliveryForAdvancePaymentItems =
			new ObservableList<OrderWithoutShipmentForAdvancePaymentItemEntity>();

		/// <summary>
		/// Строки счета без отгрузки на предоплату
		/// </summary>
		[Display(Name = "Строки счета без отгрузки на предоплату")]
		public virtual IObservableList<OrderWithoutShipmentForAdvancePaymentItemEntity> OrderWithoutDeliveryForAdvancePaymentItems
		{
			get => _orderWithoutDeliveryForAdvancePaymentItems;
			set => SetField(ref _orderWithoutDeliveryForAdvancePaymentItems, value);
		}

		/// <inheritdoc/>
		public override ReportInfo GetReportInfo(string connectionString = null) =>
			CreateReportInfo(connectionString, "Documents.BillWithoutShipmentForAdvancePayment", "bill_ws_for_advance_payment_id");
	}
}
