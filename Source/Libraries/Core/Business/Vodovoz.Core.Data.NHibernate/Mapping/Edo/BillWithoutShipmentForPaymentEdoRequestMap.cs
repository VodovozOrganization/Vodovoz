using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class BillWithoutShipmentForPaymentEdoRequestMap : SubclassMap<BillWithoutShipmentForPaymentEdoRequest>
	{
		public BillWithoutShipmentForPaymentEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestSourceType.OrderWithoutShipmentForPayment));
		}
	}
}
