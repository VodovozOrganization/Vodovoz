using System.Collections.Generic;
using QS.DomainModel.UoW;
using VodovozBusiness.Nodes;

namespace VodovozBusiness.EntityRepositories.Payments
{
	/// <summary>
	/// Репозиторий попыток списаний по автозаказам
	/// </summary>
	public interface IPaymentByTokenChargeAttemptRepository
	{
		/// <summary>
		/// Получение данных по списаниям по автозаказу
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <param name="orderByIdDesc">Сортировка по идентификатору по убыванию(свежие записи идут первыми)</param>
		/// <returns></returns>
		IEnumerable<OnlineOrderPaymentByTokenChargeAttemptNode> GetPaymentsByTokenChargeAttempts(
			IUnitOfWork uow,
			int onlineOrderId,
			bool orderByIdDesc = true
		);
	}
}
