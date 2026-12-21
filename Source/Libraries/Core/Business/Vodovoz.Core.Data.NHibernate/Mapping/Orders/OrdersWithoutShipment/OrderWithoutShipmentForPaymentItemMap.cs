using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Orders.OrdersWithoutShipment
{
	public class OrderWithoutShipmentForPaymentItemMap : ClassMap<OrderWithoutShipmentForPaymentItemEntity>
	{
		public OrderWithoutShipmentForPaymentItemMap()
		{
			Table("bill_without_shipment_for_payment_items");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			References(x => x.Order)
				.Column("order_id");

			References(x => x.OrderWithoutDeliveryForPayment)
				.Column("bill_ws_for_payment_id");
		}
	}
}
