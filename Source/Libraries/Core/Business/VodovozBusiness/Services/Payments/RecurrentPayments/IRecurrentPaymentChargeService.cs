using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Payments.RecurrentPayments
{
	/// <summary>
	/// Сервис рекуррентного списания средств по сохранённому токену карты.
	/// Вызывается без участия клиента для автозаказов (онлайн заказ, созданный из шаблона).
	/// </summary>
	public interface IRecurrentPaymentChargeService
	{
		/// <summary>
		/// Пытается списать средства по сохранённому токену рекуррентного платежа для онлайн-заказа.
		/// </summary>
		/// <param name="uow">Единица работы для чтения/сохранения данных.</param>
		/// <param name="onlineOrder">Онлайн-заказ, по которому выполняется списание.</param>
		/// < param name="attemptNumber">Номер попытки (позиция в таймлайне автосписания 1..N; ручное списание - max(журнал)+1;
		/// привязка карты при оформлении заказа - 0). Используется для идемпотентного X-Request-ID.</param>
		/// <param name="cancellationToken">Токен отмены.</param>
		/// <returns>Результат попытки списания. Никогда не бросает исключение (кроме OperationCanceledException).</returns>
		Task<RecurrentPaymentChargeResult> TryChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int attemptNumber,
			CancellationToken cancellationToken);
	}
}
