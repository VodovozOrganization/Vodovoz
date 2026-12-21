using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo.Bills;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class EdoBillDocumentItemMap : ClassMap<EdoBillDocumentItem>
	{
		public EdoBillDocumentItemMap()
		{
			Table("edo_bill_document_items");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Name)
				.Column("name");

			Map(x => x.NomenclatureId)
				.Column("nomenclature_id");

			Map(x => x.UnitName)
				.Column("unit_name");

			Map(x => x.Count)
				.Column("count");

			Map(x => x.Price)
				.Column("price");

			Map(x => x.VatRate)
				.Column("vat_rate");

			Map(x => x.VatSum)
				.Column("vat_sum");

			Map(x => x.DiscountPercent)
				.Column("discount_percent");

			Map(x => x.DiscountSum)
				.Column("discount_sum");

			Map(x => x.Sum)
				.Column("sum");

			References(x => x.BillDocument)
				.Column("edo_bill_document_id");
		}
	}
}
