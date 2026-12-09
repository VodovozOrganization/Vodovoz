using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	/// <summary>
	/// Маппинг неформализованной заявки на отправку документа заказа
	/// </summary>
	public class OrderDocumentEdoRequestMap : SubclassMap<OrderDocumentEdoRequest>
	{
		public OrderDocumentEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestSourceType.OrderDocument));
		}
	}
}
