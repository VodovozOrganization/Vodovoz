using QS.DomainModel.UoW;
using Vodovoz.Domain.Organizations;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Payments.PaymentsByToken
{
	/// <summary>
	/// Организация онлайн заказа для списаний по автозаказу:
	/// та же, что была бы выбрана для контракта заказа, создаваемого из онлайн заказа.
	/// Подбор выполняется по состоянию оплаченного заказа: платёжные данные онлайн заказа
	/// на момент списания ещё не выставлены, поэтому временно заполняются фиктивно.
	/// </summary>
	public interface IPaymentByTokenOrganizationResolver
	{
		/// <summary>
		/// Организация онлайн заказа; null, если подбирать не удалось.
		/// </summary>
		/// <param name="uow">Единица работы для чтения/сохранения данных.</param>
		/// <param name="onlineOrder">Онлайн заказ, для которого подбирается организация.</param>
		Organization GetOrganizationForOnlineOrder(IUnitOfWork uow, OnlineOrder onlineOrder);
	}
}