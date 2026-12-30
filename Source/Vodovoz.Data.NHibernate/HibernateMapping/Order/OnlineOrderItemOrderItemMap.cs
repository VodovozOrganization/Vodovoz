using FluentNHibernate.Mapping;
using VodovozBusiness.Domain.Orders;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Order
{
	public class OnlineOrderItemOrderItemMap : ClassMap<OnlineOrderItemOrderItem>
	{
		public OnlineOrderItemOrderItemMap()
		{
			Table("online_order_item_order_item");

			Id(x => x.Id).Column("id").GeneratedBy.Native();

			References(x => x.OnlineOrderItem).Column("online_order_item_id");
			References(x => x.OrderItem).Column("order_item_id");
			Map(x => x.MindboxLineId).Column("mindbox_line_id");
			Map(x => x.Quantity).Column("quantity");
			Map(x => x.BonusesWrittenOff).Column("bonuses_written_off");
		}
	}
}
