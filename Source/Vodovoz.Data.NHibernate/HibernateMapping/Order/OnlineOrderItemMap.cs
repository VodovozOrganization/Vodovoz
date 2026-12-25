using FluentNHibernate.Mapping;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Order
{
	public class OnlineOrderItemMap : ClassMap<OnlineOrderItem>
	{
		public OnlineOrderItemMap()
		{
			Table("online_order_items");
			
			Id(x => x.Id).Column("id").GeneratedBy.Native();
			
			Map(x => x.NomenclatureId).Column("first_nomenclature_id");
			Map(x => x.PromoSetId).Column("first_promo_set_id");
			Map(x => x.Price).Column("price");
			Map(x => x.Count).Column("count");
			Map(x => x.IsDiscountInMoney).Column("is_discount_money");
			Map(x => x.IsFixedPrice).Column("is_fixed_price");
			Map(x => x.GiftItem).Column("gift_item");
			Map(x => x.PercentDiscount).Column("percent_discount");
			Map(x => x.MoneyDiscount).Column("money_discount");
			Map(x => x.CountFromPromoSet).Column("count_from_promo_set");
			Map(x => x.NomenclaturePrice).Column("nomenclature_price");
			Map(x => x.DiscountFromPromoSet).Column("discount_from_promo_set");
			Map(x => x.IsDiscountInMoneyFromPromoSet).Column("is_discount_in_money_from_promo_set");
			Map(x => x.DiscountMoneyFromDiscountReasons).Column("discount_money_from_discount_reasons");
			Map(x => x.DiscountPercentFromDiscountReasons).Column("discount_percent_from_discount_reasons");
			Map(x => x.IsDiscountInMoneyFromDiscountReasons).Column("is_discount_in_money_from_discount_reasons");
			Map(x => x.BonusesWrittenOff).Column("bonuses_written_off");
			Map(x => x.PriceWithoutBonuses).Column("price_without_bonuses");
			Map(x => x.CurrentSum).Column("current_sum");

			References(x => x.OnlineOrder).Column("online_order_id");
			References(x => x.Nomenclature).Column("nomenclature_id");
			References(x => x.PromoSet).Column("promo_set_id");

			HasManyToMany(x => x.DiscountReasons)
				.Table("discount_reasons_online_order_items")
				.ParentKeyColumn("online_order_item_id")
				.ChildKeyColumn("discount_reason_id")
				.Cascade.None()
				.LazyLoad();
		}
	}
}
