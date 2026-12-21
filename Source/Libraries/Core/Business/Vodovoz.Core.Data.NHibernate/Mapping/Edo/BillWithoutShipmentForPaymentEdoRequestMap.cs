using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	/// <summary>
	/// Маппинг неформализованной заявки счета без отгрузки на постоплату
	/// </summary>
	public class BillWithoutShipmentForPaymentEdoRequestMap : SubclassMap<BillWithoutShipmentForPaymentEdoRequest>
	{
		/// <summary>
		/// Настраивает дискриминатор типа заявки и ссылку на счет
		/// </summary>
		public BillWithoutShipmentForPaymentEdoRequestMap()
		{
			DynamicUpdate();
			DiscriminatorValue(nameof(InformalEdoRequestType.BillWithoutShipmentForPayment));

			References(x => x.OrderWithoutShipmentForPayment)
				.Column("bill_ws_for_payment_id");
		}
	}
}
