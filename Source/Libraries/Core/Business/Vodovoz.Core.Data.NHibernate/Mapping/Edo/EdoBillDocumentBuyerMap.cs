using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo.Bills;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class EdoBillDocumentBuyerMap : ClassMap<EdoBillDocumentBuyer>
	{
		public EdoBillDocumentBuyerMap()
		{
			Table("edo_bill_document_buyers");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Name)
				.Column("name");

			Map(x => x.Address)
				.Column("address");

			Map(x => x.Inn)
				.Column("inn");

			Map(x => x.Kpp)
				.Column("kpp");

			Map(x => x.Contact)
				.Column("contact");

			Map(x => x.EdoAccount)
				.Column("edo_account");
		}
	}
}
