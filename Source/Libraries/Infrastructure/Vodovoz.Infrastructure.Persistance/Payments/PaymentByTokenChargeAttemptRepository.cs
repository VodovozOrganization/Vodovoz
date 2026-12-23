using System.Collections.Generic;
using System.Linq;
using QS.DomainModel.UoW;
using QS.Utilities.Text;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Domain.Employees;
using VodovozBusiness.EntityRepositories.Payments;
using VodovozBusiness.Nodes;

namespace Vodovoz.Infrastructure.Persistance.Payments
{
	public sealed class PaymentByTokenChargeAttemptRepository : IPaymentByTokenChargeAttemptRepository
	{
		public IEnumerable<OnlineOrderPaymentByTokenChargeAttemptNode> GetPaymentsByTokenChargeAttempts(
			IUnitOfWork uow,
			int onlineOrderId,
			bool orderByIdDesc = true
		)
		{
			var query =
				from chargeAttempt in uow.Session.Query<PaymentByTokenChargeAttempt>()
				join decline in uow.Session.Query<CloudPaymentsDecline>()
					on chargeAttempt.Decline equals decline
				join employeeInitiator in uow.Session.Query<Employee>()
					on chargeAttempt.EmployeeInitiatorId equals employeeInitiator.Id into employees
				from employee in employees.DefaultIfEmpty()
				where chargeAttempt.OnlineOrderId == onlineOrderId
				select new OnlineOrderPaymentByTokenChargeAttemptNode
				{
					Id = chargeAttempt.Id,
					Amount = chargeAttempt.Amount,
					CreatedAt = chargeAttempt.CreatedOn,
					Attempt = chargeAttempt.AttemptNumber,
					Initiator = chargeAttempt.Initiator,
					PaidDate = chargeAttempt.PaidDate,
					Result = chargeAttempt.Result,
					EmployeeInitiator = PersonHelper.PersonNameWithInitials(employee.LastName, employee.Name, employee.Patronymic),
					TransactionId = chargeAttempt.TransactionId.ToString(),
					Code = decline.Code,
					ClientMessage = decline.ClientMessage
				};

			if(orderByIdDesc)
			{
				query = query.OrderByDescending(x => x.Id);
			}

			return query.ToList();
		}
	}
}
