using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo.Bills;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class EdoBillDocumentSellerMap : ClassMap<EdoBillDocumentSeller>
	{
		public EdoBillDocumentSellerMap()
		{
			Table("edo_bill_document_sellers");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Name)
				.Column("name");

			Map(x => x.FullName)
				.Column("full_name");

			Map(x => x.Inn)
				.Column("inn");

			Map(x => x.Kpp)
				.Column("kpp");

			Map(x => x.Address)
				.Column("address");

			Map(x => x.Phone)
				.Column("phone");

			Map(x => x.Email)
				.Column("email");

			Map(x => x.BankName)
				.Column("bank_name");

			Map(x => x.BankCity)
				.Column("bank_city");

			Map(x => x.Bik)
				.Column("bik");

			Map(x => x.CurrentAccount)
				.Column("current_account");

			Map(x => x.CorrespondentAccount)
				.Column("correspondent_account");

			Map(x => x.LeaderName)
				.Column("leader_name");

			Map(x => x.AccountantName)
				.Column("accountant_name");

			Map(x => x.EdoAccount)
				.Column("edo_account");
		}
	}
}
