using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class DiadocCounteragentMap : ClassMap<DiadocCounteragent>
	{
		public DiadocCounteragentMap()
		{
			Table("diadoc_counteragents");
			DynamicUpdate();

			Id(x => x.Id).GeneratedBy.Native();

			Map(x => x.CreationTime).Column("creation_time");
			Map(x => x.CounteragentBoxId).Column("counteragent_box_id");
			Map(x => x.Inn).Column("inn");
			Map(x => x.Kpp).Column("kpp");
			Map(x => x.Name).Column("name");
			Map(x => x.Status).Column("status");
			Map(x => x.MessageToCounteragent).Column("message_to_counteragent");
			Map(x => x.LastEventTime).Column("last_event_time");
			Map(x => x.LastEventIndexKey).Column("last_event_index_key");
			Map(x => x.LastEventId).Column("last_event_id");
			Map(x => x.InvitationSentTime).Column("invitation_sent_time");
			Map(x => x.ErrorMessage).Column("error_message");
		}
	}
}
