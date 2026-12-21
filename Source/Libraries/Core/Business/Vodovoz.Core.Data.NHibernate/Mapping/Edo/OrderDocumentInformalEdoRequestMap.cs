using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	/// <summary>
	/// Маппинг неформализованной заявки на отправку документа заказа
	/// </summary>
	public class OrderDocumentInformalEdoRequestMap : SubclassMap<OrderDocumentInformalEdoRequest>
	{
		/// <summary>
		/// Настраивает дискриминатор типа заявки и ссылку на документ заказа
		/// </summary>
		public OrderDocumentInformalEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestType.OrderDocument));

			References(x => x.OrderDocument)
				.Column("order_document_id");
		}
	}
}
