using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	/// <summary>
	/// Маппинг неформализованной заявки счета без отгрузки на предоплату
	/// </summary>
	public class BillWithoutShipmentForAdvancePaymentEdoRequestMap : SubclassMap<BillWithoutShipmentForAdvancePaymentEdoRequest>
	{
		/// <summary>
		/// Настраивает дискриминатор типа заявки и ссылку на счет
		/// </summary>
		public BillWithoutShipmentForAdvancePaymentEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestType.BillWithoutShipmentForAdvancePayment));

			References(x => x.OrderWithoutShipmentForAdvancePayment)
				.Column("bill_ws_for_advance_payment_id");
		}
	}
}
