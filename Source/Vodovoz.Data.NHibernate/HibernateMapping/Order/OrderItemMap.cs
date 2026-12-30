using FluentNHibernate.Mapping;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Order
{
	public class OrderItemMap : ClassMap<OrderItem>
	{
		public OrderItemMap()
		{
			Table("order_items");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id).Column("id").GeneratedBy.Native();

			Map(x => x.ActualCount).Column("actual_count");
			Map(x => x.Count).Column("count");
			Map(x => x.IsDiscountInMoney).Column("is_discount_in_money");
			Map(x => x.Discount).Column("discount");
			Map(x => x.OriginalDiscount).Column("original_discount");
			Map(x => x.DiscountMoney).Column("discount_money");
			Map(x => x.OriginalDiscountMoney).Column("original_discount_money");
			Map(x => x.DiscountByStock).Column("discount_by_stock");
			Map(x => x.IncludeNDS).Column("include_nds");
			Map(x => x.Price).Column("price");
			Map(x => x.BonusesWrittenOff).Column("bonuses_written_off");
			Map(x => x.MindboxLineId).Column("mindbox_line_id");

			HasMany(x => x.MindboxAllocations)
				.KeyColumn("order_item_id")
				.Inverse()
				.Cascade.AllDeleteOrphan()
				.LazyLoad();
			Map(x => x.IsUserPrice).Column("is_user_price");
			Map(x => x.ValueAddedTax).Column("value_added_tax");
			Map(x => x.RentType).Column("rent_type");
			Map(x => x.OrderItemRentSubType).Column("rent_sub_type");
			Map(x => x.RentCount).Column("rent_count");
			Map(x => x.RentEquipmentCount).Column("rent_equipment_count");
			Map(x => x.IsAlternativePrice).Column("is_alternative_price");
			Map(x => x.GiftItem).Column("gift_item");

			References(x => x.CounterpartyMovementOperation).Column("counterparty_movement_operation_id").Cascade.All();
			References(x => x.Equipment).Column("equipment_id");
			References(x => x.Nomenclature).Column("nomenclature_id");
			References(x => x.Order).Column("order_id");
			References(x => x.PromoSet).Column("promotional_set_id");
			References(x => x.PaidRentPackage).Column("paid_rent_package_id");
			References(x => x.FreeRentPackage).Column("free_rent_package_id");
			References(x => x.CopiedFromUndelivery).Column("copied_from_undelivery_id");
			References(x => x.PersonalDiscount).Column("personal_discount_id");

			HasManyToMany(x => x.DiscountReasons)
				.Table("discount_reasons_order_items")       
				.ParentKeyColumn("order_item_id")    
				.ChildKeyColumn("discount_reason_id")
				.Cascade.None()
				.LazyLoad();

			HasManyToMany(x => x.OriginalDiscountReasons)
				.Table("original_discount_reasons_order_items")
				.ParentKeyColumn("order_item_id")
				.ChildKeyColumn("discount_reason_id")
				.Cascade.None()
				.LazyLoad();
		}
	}
}
