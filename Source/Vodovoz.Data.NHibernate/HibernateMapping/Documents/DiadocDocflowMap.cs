using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Documents
{
	public class DiadocDocflowMap : ClassMap<DiadocDocflow>
	{
		public DiadocDocflowMap()
		{
			Table("diadoc_docflows");
			DynamicUpdate();

			Id(x => x.Id).GeneratedBy.Native();

			Map(x => x.CreationTime).Column("creation_time");
			Map(x => x.EdoDocumentId).Column("edo_document_id");
			Map(x => x.MessageId).Column("message_id");
			Map(x => x.EntityId).Column("entity_id");
			Map(x => x.CounteragentBoxId).Column("counteragent_box_id");
			Map(x => x.TypeNamedId).Column("type_named_id");
			Map(x => x.Function).Column("function");
			Map(x => x.Version).Column("version");
			Map(x => x.WorkflowId).Column("workflow_id");
			Map(x => x.Title).Column("title");
			Map(x => x.DocumentDirection).Column("document_direction");
			Map(x => x.IsReceived).Column("is_received");
			Map(x => x.LastEventId).Column("last_event_id");
			Map(x => x.LastEventTime).Column("last_event_time");
			Map(x => x.LastEventIndexKey).Column("last_event_index_key");
			Map(x => x.DocFlowState).Column("state");
			Map(x => x.StateChangeTime).Column("state_change_time");
			Map(x => x.ErrorMessage).Column("error_message");
			Map(x => x.StatusText).Column("status_text");
			Map(x => x.TrueMarkTraceabilityStatus).Column("true_mark_traceability_status");
		}
	}
}
