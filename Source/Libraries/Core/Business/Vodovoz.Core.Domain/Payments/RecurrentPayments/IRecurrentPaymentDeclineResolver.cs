using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;

namespace Vodovoz.Core.Domain.Payments.RecurrentPayments
{
	/// <summary>
	/// Резолвер отказа: определяет запись об отказе по коду CloudPayments
	/// </summary>
	public interface IRecurrentPaymentDeclineResolver
	{
		/// <summary>
		/// Определить запись об отказе по коду CloudPayments.
		/// ThreeDsRequired всегда считается жестким отказом.
		/// Неизвестный код - мягкий отказ (повторная попытка безопасна);
		/// заводится отдельная запись справочника, чтобы код ответа был виден в журнале попыток.
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="chargeResult">Результат списания средств по токену</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Запись об отказе</returns>
		Task<CloudPaymentsDecline> ResolveAsync(
			IUnitOfWork uow,
			RecurrentPaymentChargeResult chargeResult,
			CancellationToken cancellationToken);
	}
}