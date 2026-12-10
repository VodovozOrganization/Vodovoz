using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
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
		/// <param name="cancellationToken">Токен отмены.</param>
		/// <returns>Результат попытки списания. Никогда не бросает исключение (кроме OperationCanceledException).</returns>
		Task<RecurrentPaymentChargeResult> TryChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken);
	}
}
