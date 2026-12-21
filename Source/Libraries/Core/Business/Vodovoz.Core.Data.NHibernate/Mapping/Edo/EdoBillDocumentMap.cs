using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo.Bills;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class EdoBillDocumentMap : ClassMap<EdoBillDocument>
	{
		public EdoBillDocumentMap()
		{
			Table("edo_bill_documents");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Type)
				.Column("type");

			Map(x => x.SourceDocumentId)
				.Column("source_document_id");

			Map(x => x.Number)
				.Column("number");

			Map(x => x.Date)
				.Column("date");

			Map(x => x.Sum)
				.Column("sum");

			Map(x => x.VatSum)
				.Column("vat_sum");

			Map(x => x.Author)
				.Column("author");

			Map(x => x.ContactPhone)
				.Column("contact_phone");

			Map(x => x.DeliveryAddress)
				.Column("delivery_address");

			Map(x => x.IsSpecial)
				.Column("is_special");

			Map(x => x.IsWithoutVat)
				.Column("is_without_vat");

			Map(x => x.HideDeliveryPoint)
				.Column("hide_delivery_point");

			Map(x => x.Basis)
				.Column("basis");

			Map(x => x.CargoReceiver)
				.Column("cargo_receiver");

			Map(x => x.GovContract)
				.Column("gov_contract");

			References(x => x.Seller)
				.Column("seller_id")
				.Cascade.All();

			References(x => x.Buyer)
				.Column("buyer_id")
				.Cascade.All();

			HasMany(x => x.Items)
				.KeyColumn("edo_bill_document_id")
				.Cascade.AllDeleteOrphan()
				.Inverse()
				.Not.LazyLoad();
		}
	}
}
