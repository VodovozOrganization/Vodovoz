using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class BillWithoutShipmentForAdvancePaymentEdoRequestMap : SubclassMap<BillWithoutShipmentForAdvancePaymentEdoRequest>
	{
		public BillWithoutShipmentForAdvancePaymentEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestSourceType.OrderWithoutShipmentForAdvancePayment));
		}
	}
}
