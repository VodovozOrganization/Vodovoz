using FluentNHibernate.Mapping;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Order
{
	public class OnlineOrderTemplateArchivingReasonMap : ClassMap<OnlineOrderTemplateArchivingReason>
	{
		public OnlineOrderTemplateArchivingReasonMap()
		{
			Table("online_orders_templates_archiving_reasons");

			Id(x => x.Id).Column("id").GeneratedBy.Native();

			Map(x => x.Name).Column("name");
			Map(x => x.IsArchive).Column("is_archive");
		}
	}
}
