using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Payments
{
	public class PaymentByTokenChargeAttemptMap : ClassMap<PaymentByTokenChargeAttempt>
	{
		public PaymentByTokenChargeAttemptMap()
		{
			Table("payments_by_token_charge_attempts");

			Id(x => x.Id)
				.Column("id")
				.GeneratedBy.Native();

			Map(x => x.TemplateId)
				.Column("template_id")
				.Not.Nullable();

			Map(x => x.OnlineOrderId)
				.Column("online_order_id");

			Map(x => x.AttemptNumber)
				.Column("attempt_number")
				.Not.Nullable();

			Map(x => x.Initiator)
				.Column("initiator")
				.Not.Nullable();

			Map(x => x.Amount)
				.Column("amount")
				.Not.Nullable();

			Map(x => x.Result)
				.Column("result")
				.Not.Nullable();

			Map(x => x.TransactionId)
				.Column("transaction_id");

			Map(x => x.ErrorMessage)
				.Column("error_message")
				.Length(1000);

			Map(x => x.CreatedOn)
				.Column("created_on")
				.Not.Nullable();
			
			Map(x => x.PaidDate)
				.Column("paid_date");

			Map(x => x.EmployeeInitiatorId)
				.Column("employee_initiator_id");

			Map(x => x.OrganizationId)
				.Column("organization_id");

			References(x => x.Decline)
				.Column("decline_id");
		}
	}
}
