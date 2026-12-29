using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.NHibernate.Edo
{
	public class DiadocEdoDocflowLastProcessTimeMap : ClassMap<DiadocEdoDocflowLastProcessTime>
	{
		public DiadocEdoDocflowLastProcessTimeMap()
		{
			Table("diadoc_edo_docflow_last_process_times");
			DynamicUpdate();

			Id(x => x.Id).GeneratedBy.Native();

			Map(x => x.OrganizationId).Column("organization_id");
			Map(x => x.EdoAccountId).Column("edo_account_id");
			Map(x => x.LastProcessedEventTime).Column("last_processed_event_time");
			Map(x => x.LastProcessedEventIndexKey).Column("last_processed_event_index_key");
			Map(x => x.LastProcessedCounteragentEventTime).Column("last_processed_counteragent_event_time");
			Map(x => x.LastProcessedCounteragentEventIndexKey).Column("last_processed_counteragent_event_index_key");
		}
	}
}
