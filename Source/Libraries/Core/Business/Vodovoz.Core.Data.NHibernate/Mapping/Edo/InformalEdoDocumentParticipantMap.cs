using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class InformalEdoDocumentParticipantMap : ClassMap<InformalEdoDocumentParticipant>
	{
		public InformalEdoDocumentParticipantMap()
		{
			Table("edo_informal_document_participants");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Inn)
				.Column("inn");

			Map(x => x.Kpp)
				.Column("kpp");

			Map(x => x.FullName)
				.Column("full_name");

			Map(x => x.EdoAccount)
				.Column("edo_account");
		}
	}
}
