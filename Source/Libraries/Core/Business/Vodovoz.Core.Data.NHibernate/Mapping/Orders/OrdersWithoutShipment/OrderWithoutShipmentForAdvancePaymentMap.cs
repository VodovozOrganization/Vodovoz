using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Orders.OrdersWithoutShipment
{
	public class OrderWithoutShipmentForAdvancePaymentMap : ClassMap<OrderWithoutShipmentForAdvancePaymentEntity>
	{
		public OrderWithoutShipmentForAdvancePaymentMap()
		{
			Table("bills_without_shipment_for_advance_payment");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.CreateDate)
				.Column("create_date")
				.ReadOnly();

			Map(x => x.IsBillWithoutShipmentSent)
				.Column("is_bill_sent");

			References(x => x.Author)
				.Column("author_id");

			References(x => x.Client)
				.Column("client_id");

			References(x => x.Organization)
				.Column("organization_id");

			HasMany(x => x.OrderWithoutDeliveryForAdvancePaymentItems)
				.KeyColumn("bill_ws_for_advance_payment_id")
				.Cascade.AllDeleteOrphan()
				.Inverse()
				.LazyLoad();
		}
	}
}
