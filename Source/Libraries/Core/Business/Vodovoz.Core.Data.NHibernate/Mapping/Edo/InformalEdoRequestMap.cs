using FluentNHibernate.Mapping;
using NHibernate.Type;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class InformalEdoRequestMap : ClassMap<InformalEdoRequest>
	{
		/// <summary>
		/// Тип документа заказа читается из документа, на который ссылается заявка.
		/// Для счетов без отгрузки тип совпадает со значением источника заявки.
		/// </summary>
		private const string OrderDocumentTypeFormula =
			"(case source_document_type " +
			"when 'OrderDocument' then (select od.type from order_documents od where od.id = source_document_id) " +
			"when 'OrderWithoutShipmentForDebt' then 'BillWSForDebt' " +
			"when 'OrderWithoutShipmentForAdvancePayment' then 'BillWSForAdvancePayment' " +
			"when 'OrderWithoutShipmentForPayment' then 'BillWSForPayment' " +
			"else source_document_type end)";

		public InformalEdoRequestMap()
		{
			Table("edo_informal_requests");
			DynamicUpdate();
			OptimisticLock.All();

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			DiscriminateSubClassesOnColumn("source_document_type");

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Time)
				.Column("time")
				.ReadOnly();

			Map(x => x.Source)
				.Column("source");

			Map(x => x.SourceDocumentId)
				.Column("source_document_id")
				.Not.Update();

			Map(x => x.DocumentType)
				.Column("document_type")
				.ReadOnly();

			Map(x => x.OrderDocumentType)
				.Formula(OrderDocumentTypeFormula)
				.CustomType<EnumStringType<OrderDocumentType>>()
				.ReadOnly();

			References(x => x.Task)
				.Column("order_document_task_id")
				.Cascade.All()
				.Not.LazyLoad()
				.Unique();

			References(x => x.Order)
				.Column("order_id")
				.Cascade.All();

			References(x => x.Author)
				.Column("author_id")
				.Cascade.All();
		}
	}
}
