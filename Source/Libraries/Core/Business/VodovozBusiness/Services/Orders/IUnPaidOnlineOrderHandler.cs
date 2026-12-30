using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Orders
{
	public interface IUnPaidOnlineOrderHandler
	{
		Task TryMoveToManualProcessingWaitingForPaymentOnlineOrders(IUnitOfWork uow, CancellationToken cancellationToken);
		Result CanChangePaymentType(IUnitOfWork uow, OnlineOrder onlineOrder);

		/// <summary>
		/// Отправляет уведомление клиенту о заказе, ожидающем оплаты.
		/// </summary>
		Task SendWaitingForPaymentNotificationsAsync(IUnitOfWork uow, CancellationToken cancellationToken);

		/// <summary>
		/// Обработка онлайн заказа с постоплатой после создания шаблона
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrder">Онлайн заказ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns></returns>
		Task ProcessPostPaymentOnlineOrderWithTemplate(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken
		);
	}
}
