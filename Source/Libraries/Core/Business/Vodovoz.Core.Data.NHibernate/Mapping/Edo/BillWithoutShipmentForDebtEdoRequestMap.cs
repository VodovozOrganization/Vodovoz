using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class BillWithoutShipmentForDebtEdoRequestMap : SubclassMap<BillWithoutShipmentForDebtEdoRequest>
	{
		public BillWithoutShipmentForDebtEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestSourceType.OrderWithoutShipmentForDebt));
		}
	}
}
