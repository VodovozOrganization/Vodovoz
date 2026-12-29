using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class DiadocOutgoingContainerMap : ClassMap<DiadocOutgoingContainer>
	{
		public DiadocOutgoingContainerMap()
		{
			Table("diadoc_outgoing_containers");
			DynamicUpdate();

			Id(x => x.Id).GeneratedBy.Native();
			Map(x => x.CreationTime).Column("creation_time");
			Map(x => x.EdoDocumentId).Column("edo_document_id");
			Map(x => x.EdoTaskId).Column("edo_task_id");
			Map(x => x.FromBoxId).Column("from_box_id");
			Map(x => x.ToBoxId).Column("to_box_id");
			Map(x => x.TypeNamedId).Column("type_named_id");
			Map(x => x.Function).Column("function");
			Map(x => x.Version).Column("version");
			Map(x => x.Content).Column("content").LazyLoad();
			Map(x => x.Signature).Column("signature").LazyLoad();
			Map(x => x.Status).Column("status");
			Map(x => x.ErrorMessage).Column("error_message");
			Map(x => x.MessageId).Column("message_id");
			Map(x => x.EntityId).Column("entity_id");
			Map(x => x.Attempts).Column("attempts");
			Map(x => x.SendTime).Column("send_time");
			Map(x => x.NextAttemptTime).Column("next_attempt_time");
		}
	}
}
