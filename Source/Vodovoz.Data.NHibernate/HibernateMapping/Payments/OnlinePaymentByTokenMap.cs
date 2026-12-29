using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Payments
{
	public class OnlinePaymentByTokenMap : ClassMap<OnlinePaymentByToken>
	{
		public OnlinePaymentByTokenMap()
		{
			Table("online_payments_by_token");

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Source)
				.Column("source")
				.Not.Nullable();

			Map(x => x.ExternalCounterpartyId)
				.Column("external_counterparty_id");

			Map(x => x.OnlineOrderTemplateId)
				.Column("online_order_template_id")
				.Not.Nullable();

			Map(x => x.OrganizationId)
				.Column("organization_id")
				.Not.Nullable();

			Map(x => x.AccountId)
				.Column("account_id")
				.Not.Nullable();

			Map(x => x.Token)
				.Column("token")
				.Not.Nullable();

			Map(x => x.CardLastFour)
				.Column("card_last_four");

			Map(x => x.CardType)
				.Column("card_type");

			Map(x => x.State)
				.Column("state")
				.Not.Nullable();
		}
	}
}
