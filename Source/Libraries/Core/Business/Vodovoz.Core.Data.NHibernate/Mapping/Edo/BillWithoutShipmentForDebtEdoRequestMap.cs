using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	/// <summary>
	/// Маппинг неформализованной заявки счета без отгрузки на долг
	/// </summary>
	public class BillWithoutShipmentForDebtEdoRequestMap : SubclassMap<BillWithoutShipmentForDebtEdoRequest>
	{
		/// <summary>
		/// Настраивает дискриминатор типа заявки и ссылку на счет
		/// </summary>
		public BillWithoutShipmentForDebtEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestType.BillWithoutShipmentForDebt));

			References(x => x.OrderWithoutShipmentForDebt)
				.Column("bill_ws_for_debt_id");
		}
	}
}
