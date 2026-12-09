using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class BillEdoDocumentMap : ClassMap<BillEdoDocument>
	{
		public BillEdoDocumentMap()
		{
			Table("edo_bill_documents");
			DynamicUpdate();
			OptimisticLock.All();

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.CreationTime)
				.Column("creation_time")
				.ReadOnly();

			Map(x => x.OrderDocumentTaskId)
				.Column("order_document_task_id")
				.Not.Update();

			Map(x => x.OutgoingDocumentId)
				.Column("outgoing_document_id");

			Map(x => x.SourceDocumentId)
				.Column("source_document_id")
				.Not.Update();

			Map(x => x.OrderId)
				.Column("order_id")
				.Not.Update();

			Map(x => x.FileId)
				.Column("file_id")
				.Not.Update();

			Map(x => x.BillNumber)
				.Column("bill_number");

			Map(x => x.DocumentDate)
				.Column("document_date");

			Map(x => x.Sum)
				.Column("sum")
				.Precision(10)
				.Scale(2);

			Map(x => x.FileName)
				.Column("file_name");

			Map(x => x.OrganizationInn)
				.Column("organization_inn");

			Map(x => x.OrganizationKpp)
				.Column("organization_kpp");

			Map(x => x.OrganizationFullName)
				.Column("organization_full_name");

			Map(x => x.OrganizationTaxcomEdoAccountId)
				.Column("organization_taxcom_edo_account_id");

			Map(x => x.CounterpartyInn)
				.Column("counterparty_inn");

			Map(x => x.CounterpartyKpp)
				.Column("counterparty_kpp");

			Map(x => x.CounterpartyFullName)
				.Column("counterparty_full_name");

			Map(x => x.CounterpartyTaxcomEdoAccountId)
				.Column("counterparty_taxcom_edo_account_id");
		}
	}
}
