using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Goods.NomenclaturesOnlineParameters;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Nodes;

namespace Vodovoz.EntityRepositories.Orders
{
	public interface IPromotionalSetRepository
	{
		/// <summary>
		/// Возврат словаря, у которого ключ это <see cref="PromotionalSet.Id"/>,
		/// а значение - массив с <see cref="Order.Id"/>, для всех точек доставок
		/// похожих по полям <see cref="DeliveryPoint.City"/>,
		/// <see cref="DeliveryPoint.Street"/>, <see cref="DeliveryPoint.Building"/>,
		/// <see cref="DeliveryPoint.Room"/>
		/// </summary>
		/// <returns>Словарь</returns>
		/// <param name="uow">Unit Of Work</param>
		/// <param name="saleSource">Источник продажи(заказ, шаблон), из которого берётся точка доставки</param>
		/// <param name="ignoreCurrentSource">Если <c>true</c>, то в выборке будет
		/// игнорироваться заказ передаваемый в качестве параметра <paramref name="saleSource"/></param>
		Dictionary<int, int[]> GetPromotionalSetsAndCorrespondingOrdersForDeliveryPoint(
			IUnitOfWork uow, ISaleSource saleSource, bool ignoreCurrentSource = false);
		bool AddressHasAlreadyBeenUsedForPromoForNewClients(IUnitOfWork uow, DeliveryPoint deliveryPoint);
		/// <summary>
		/// Получение данных по промонаборам онлайн заказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <returns></returns>
		IEnumerable<OnlineOrderPromoSetNode> GetOnlineOrderPromoSetsData(IUnitOfWork uow, int onlineOrderId);
		/// <summary>
		/// Получение данных по товарам промонаборов онлайн заказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <returns></returns>
		IEnumerable<OnlineOrderPromoSetItemNode> GetOnlineOrderPromoSetItemsData(IUnitOfWork uow, int onlineOrderId);
		/// <summary>
		/// Есть ли среди списка идентификаторов промонаборов промики для новых клиентов
		/// </summary>
		/// <param name="uow">Unit Of Work</param>
		/// <param name="promotionalSetIds">Идентификаторы промонаборов</param>
		/// <returns></returns>
		bool HasPromoSetsForNewClients(IUnitOfWork uow, IEnumerable<int> promotionalSetIds);

		/// <summary>
		/// Доступность для продажи через ИПЗ
		/// </summary>
		/// <param name="uow">Unit Of Work</param>
		/// <param name="promoSetId">Идентификатор промонабора</param>
		/// <param name="parameterType">Тип онлайн параметра</param>
		/// <returns></returns>
		bool AvailableForSaleBySource(IUnitOfWork uow, int promoSetId, GoodsOnlineParameterType parameterType);
	}
}
