using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;

namespace EdoService.Library.Factories
{
	/// <summary>
	/// Создает неформализованные заявки на отправку счетов
	/// </summary>
	public interface IBillEdoRequestFactory
	{
		/// <summary>
		/// Создает заявку счета из сохраненного заказа
		/// </summary>
		/// <param name="uow">Единица работы, в которой сохраняется заявка</param>
		/// <param name="order">Сохраненный заказ</param>
		/// <param name="type">Обычный или особый счет</param>
		/// <returns>Новая заявка со ссылкой на счет заказа</returns>
		InformalEdoRequest Create(IUnitOfWork uow, Order order, OrderDocumentType type);

		/// <summary>
		/// Создает заявку сохраненного счета без отгрузки
		/// </summary>
		/// <param name="uow">Единица работы, в которой сохраняется заявка</param>
		/// <param name="bill">Счет на долг, предоплату или постоплату</param>
		/// <returns>Новая заявка со ссылкой на счет без отгрузки</returns>
		InformalEdoRequest Create(IUnitOfWork uow, IOrderWithoutShipment bill);
	}
}
