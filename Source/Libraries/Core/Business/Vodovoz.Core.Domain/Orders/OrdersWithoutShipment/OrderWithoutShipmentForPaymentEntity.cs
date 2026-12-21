using QS.DomainModel.Entity;
using QS.DomainModel.Entity.EntityPermissions;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using QS.Report;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Счет без отгрузки на постоплату
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "счета без отгрузки на постоплату",
		Nominative = "счет без отгрузки на постоплату",
		Prepositional = "счете без отгрузки на постоплату",
		PrepositionalPlural = "счетах без отгрузки на постоплату")]
	[EntityPermission]
	[HistoryTrace]
	public class OrderWithoutShipmentForPaymentEntity : OrderWithoutShipmentEntityBase
	{
		private IObservableList<OrderWithoutShipmentForPaymentItemEntity> _orderWithoutDeliveryForPaymentItems =
			new ObservableList<OrderWithoutShipmentForPaymentItemEntity>();

		/// <summary>
		/// Строки счета без отгрузки на постоплату
		/// </summary>
		[Display(Name = "Строки счета без отгрузки на постоплату")]
		public virtual IObservableList<OrderWithoutShipmentForPaymentItemEntity> OrderWithoutDeliveryForPaymentItems
		{
			get => _orderWithoutDeliveryForPaymentItems;
			set => SetField(ref _orderWithoutDeliveryForPaymentItems, value);
		}

		/// <inheritdoc/>
		public override ReportInfo GetReportInfo(string connectionString = null) =>
			CreateReportInfo(connectionString, "Documents.BillWithoutShipmentForPayment", "bill_ws_for_payment_id");
	}
}
