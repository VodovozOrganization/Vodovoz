using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <summary>
	/// Общая логика успешного списания по токену (воркер автосписания + ручное списание по кнопке),
	/// чтобы не разъезжалась между сценариями.
	/// </summary>
	public interface IPaymentByTokenChargeSuccessHandler
	{
		/// <summary>
		/// Отметить заказ оплаченным (снимает проблему со списанием),
		/// вернуть токен в Attached и шаблон из RequiresAttention в Active (если расхождений нет),
		/// и поставить пуш OrderPaid.
		/// Изменения сохраняются в рамках переданной единицы работы вызывающей стороной (commit на её совести).
		/// </summary>
		Task HandleAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken);
	}
}
