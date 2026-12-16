using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Results;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <summary>
	/// Ручное списание по кнопке "Повторить списание" в карточке онлайн-заказа (ТЗ 5904, п.3.2, #7).
	/// </summary>
	public interface IManualPaymentByTokenChargeService
	{
		/// <summary>
		/// Выполнить ручное списание по сохраненному токену. Проверки доступности сценария:
		/// заказ не оплачен, не отменен, форма оплаты допускает онлайн-списание, у шаблона есть токен.
		/// Коммит единицы работы на вызывающей стороне.
		/// </summary>
		Task<Result<ManualPaymentByTokenChargeResult>> ChargeAsync(
			IUnitOfWork uow,
			int onlineOrderId,
			int? employeeId,
			CancellationToken cancellationToken);
	}
}
