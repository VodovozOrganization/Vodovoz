using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Sale;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Sale
{
	public class OnlineOrderTemplateMap : ClassMap<OnlineOrderTemplate>
	{
		public OnlineOrderTemplateMap()
		{
			Table("online_orders_templates");
			OptimisticLock.Version();
			
			Version(x => x.Version)
				.Column("version");
			
			Id(x => x.Id).Column("id").GeneratedBy.Native();

			Map(x => x.CreatedAt).Column("created_at");
			Map(x => x.SourceOnlineOrderId).Column("source_online_order_id");
			Map(x => x.LastOnlineOrderId).Column("last_online_order_id");
			Map(x => x.CounterpartyId).Column("counterparty_id");
			Map(x => x.DeliveryPointId).Column("delivery_point_id");
			Map(x => x.AuthorId).Column("author_id");
			Map(x => x.BottlesReturn).Column("bottles_return");
			Map(x => x.CallBeforeArrivalMinutes).Column("call_before_arrival_minutes");
			Map(x => x.DontArriveBeforeInterval).Column("dont_arrive_before_interval");
			Map(x => x.Comment).Column("comment");
			Map(x => x.ContactPhone).Column("contact_phone");
			Map(x => x.ExternalCounterpartyId).Column("external_counterparty_id");
			Map(x => x.IsNeedConfirmationByCall).Column("is_need_confirmation_by_call");
			Map(x => x.IsSelfDelivery).Column("is_self_delivery");
			Map(x => x.IsFastDelivery).Column("is_fast_delivery");
			Map(x => x.SelfDeliveryGeoGroupId).Column("self_delivery_geo_group_id");
			Map(x => x.Source).Column("source");
			Map(x => x.PaymentType).Column("payment_type");
			Map(x => x.Status).Column("status");
			Map(x => x.HasDiscrepancies).Column("has_discrepancies");
			
			Component(x => x.Schedule,
				m =>
				{
					m.Map(x => x.Weekday).Column("weekday");
					m.Map(x => x.DayOfMonth).Column("day_of_month");
					m.Map(x => x.DeliveryScheduleId).Column("delivery_schedule_id");
					m.Map(x => x.FirstDeliveryDate).Column("first_delivery_date");
					m.Map(x => x.NearestDeliveryDate).Column("nearest_delivery_date");
					m.Map(x => x.NextDeliveryDate).Column("next_delivery_date");
					m.Map(x => x.RepeatEveryWeeks).Column("repeat_every_weeks");
					m.Map(x => x.ScheduleType).Column("schedule_type");
				});
			
			References(x => x.RecurrentPayment)
				.Column("recurrent_payment_id");
			
			HasMany(x => x.SaleItems)
				.Table("online_order_templates_sale_items")
				.KeyColumn("template_id")
				.Element("id")
				.Inverse()
				;

			HasMany(x => x.PromoSets)
				.Table("online_orders_templates_promo_sets")
				.KeyColumn("template_id")
				.Element("id")
				.Inverse()
				;

			HasMany(x => x.FreeRentPackages)
				.Table("online_orders_templates_free_rent_packages")
				.KeyColumn("template_id")
				.Element("id")
				.Inverse()
				;
		}
	}
}
