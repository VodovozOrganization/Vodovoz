using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class InformalEdoRequestMap : ClassMap<InformalEdoRequest>
	{
		public InformalEdoRequestMap()
		{
			Table("edo_informal_requests");
			DynamicUpdate();
			OptimisticLock.All();

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			DiscriminateSubClassesOnColumn("document_type");

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Time)
				.Column("time")
				.ReadOnly();

			Map(x => x.Source)
				.Column("source");

			Map(x => x.LegacyOrderDocumentType)
				.Column("order_document_type");

			Map(x => x.LegacySourceDocumentId)
				.Column("source_document_id")
				.Not.Update();

			References(x => x.Task)
				.Column("order_document_task_id")
				.Cascade.All()
				.Not.LazyLoad()
				.Unique();

			References(x => x.Order)
				.Column("order_id")
				.Cascade.None();

			References(x => x.Author)
				.Column("author_id")
				.Cascade.All();
		}
	}
}
