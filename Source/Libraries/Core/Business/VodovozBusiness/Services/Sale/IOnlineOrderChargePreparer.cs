using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Sale
{
	/// <summary>
	/// Подготовщик автозаказа к списанию по токену
	/// </summary>
	public interface IOnlineOrderChargePreparer
	{
		/// <summary>
		/// Готовит онлайн заказ к списанию: обновляет цены позиций, промонаборов и пакетов аренды,
		/// автокорректирует строку платной доставки и пересчитывает сумму заказа по текущим ценам.
		/// Сумма считается так же, как её считает валидатор (ValidateTotalSum),
		/// поэтому валидация проходит без ложных расхождений
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrder">Автозаказ(онлайн заказ)</param>
		/// <param name="cancellationToken">Токен отмены операции</param>
		/// <returns></returns>
		Task PrepareForChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken
		);
	}
}
