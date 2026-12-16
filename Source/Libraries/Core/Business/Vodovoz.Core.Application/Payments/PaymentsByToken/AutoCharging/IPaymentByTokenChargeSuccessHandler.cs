using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <summary>
	/// Общая логика успешного рекуррентного списания (воркер автосписания + ручное списание по кнопке),
	/// чтобы не разъезжалась между сценариями.
	/// </summary>
	public interface IPaymentByTokenChargeSuccessHandler
	{
		/// <summary>
		/// Отметить заказ оплаченным, вернуть шаблон из PaymentProblem в Active (если был) и поставить пуш OrderPaid.
		/// Изменения сохраняются в рамках переданной единицы работы вызывающей стороной (commit на её совести).
		/// </summary>
		Task HandleAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken);
	}
}
