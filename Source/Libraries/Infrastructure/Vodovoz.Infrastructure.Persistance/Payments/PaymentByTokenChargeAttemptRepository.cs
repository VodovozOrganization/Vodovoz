using System.Collections;
using System.Collections.Generic;
using System.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Domain.Employees;
using VodovozBusiness.EntityRepositories.Payments;
using VodovozBusiness.Nodes;

namespace Vodovoz.Infrastructure.Persistance.Payments
{
	public sealed class PaymentByTokenChargeAttemptRepository : IPaymentByTokenChargeAttemptRepository
	{
		public IEnumerable<PaymentByTokenChargeAttemptNode> GetPaymentsByTokenChargeAttempts(
			IUnitOfWork uow,
			int onlineOrderId
		)
		{
			var query =
				from chargeAttempt in uow.Session.Query<PaymentByTokenChargeAttempt>()
				join decline in uow.Session.Query<CloudPaymentsDecline>()
					on chargeAttempt.Decline equals decline
				join employeeInitiator in uow.Session.Query<Employee>()
					on chargeAttempt.EmployeeInitiatorId equals employeeInitiator.Id
				where chargeAttempt.OnlineOrderId == onlineOrderId
				select new PaymentByTokenChargeAttemptNode
				{
					Id = chargeAttempt.Id,
					Amount = chargeAttempt.Amount,
					CreatedAt = chargeAttempt.CreatedOn,
					Attempt = chargeAttempt.AttemptNumber,
					Initiator = chargeAttempt.Initiator,
					PaidDate = chargeAttempt.PaidDate,
					Result = chargeAttempt.Result,
					EmployeeInitiator = employeeInitiator.GetPersonNameWithInitials(),
					TransactionId = chargeAttempt.TransactionId.ToString(),
					Code = decline.Code,
					ClientMessage = decline.ClientMessage
				};

			return query.ToList();
		}
	}
}
