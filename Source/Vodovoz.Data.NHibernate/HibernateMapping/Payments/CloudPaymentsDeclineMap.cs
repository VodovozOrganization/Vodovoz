using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Payments
{
	public class CloudPaymentsDeclineMap : ClassMap<CloudPaymentsDecline>
	{
		public CloudPaymentsDeclineMap()
		{
			Table("cloud_payments_declines");

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.Code)
				.Column("code")
				.Not.Nullable()
				.Length(50);

			Map(x => x.DeclineType)
				.Column("decline_type")
				.Not.Nullable();

			Map(x => x.ClientMessage)
				.Column("client_message")
				.Not.Nullable()
				.Length(500);
		}
	}
}
