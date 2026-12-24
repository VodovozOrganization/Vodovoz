using System;
using System.Collections;
using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Orders;

namespace Vodovoz.EntityRepositories.Orders
{
	public interface IOnlineOrderRepository
	{
		OnlineOrder GetOnlineOrderByExternalId(IUnitOfWork uow, Guid externalId);
		IEnumerable<OnlineOrder> GetOnlineOrdersDuplicates(IUnitOfWork uow, OnlineOrder currentOnlineOrder, DateTime? createdAt = null);
		OnlineOrder GetOnlineOrderById(IUnitOfWork uow, int onlineOrderId);
		IEnumerable<OnlineOrder> GetWaitingForPaymentOnlineOrders(IUnitOfWork uow);

		/// <summary>
		/// Проверка существования онлайн заказа в БД
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOderId">Идентификатор онлайн заказа</param>
		/// <returns>true - существует, false - нет</returns>
		bool OnlineOrderExists(IUnitOfWork uow, int onlineOderId);

		/// <summary>
		/// Проверяет, что онлайн заказ принадлежит контрагенту
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <param name="counterpartyId">Идентификатор клиента</param>
		/// <returns></returns>
		bool OnlineOrderFromCounterparty(IUnitOfWork uow, int onlineOrderId, int? counterpartyId);

		/// <summary>
		/// Включен автозаказ у онлайн заказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <returns></returns>
		bool IsAutoOrderEnabled(IUnitOfWork uow, int onlineOrderId);

		/// <summary>
		/// Получение даты доставки онлайн заказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="onlineOrderId">Идентификатор онлайн заказа</param>
		/// <returns></returns>
		DateTime GetOnlineOrderDeliveryDate(IUnitOfWork uow, int onlineOrderId);

		/// <summary>
		/// Получение онлайн заказов в статусе ожидании настройки автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <returns></returns>
		IEnumerable<OnlineOrder> GetPendingAutoOrderSettingsOnlineOrders(IUnitOfWork uow);
		
		/// <summary>
		/// Получение идентификаторов онлайн заказов автозаказов для автосписания:
		/// шаблон в статусе Active/Paused, оплата online/sbp, есть сохранённый рабочий токен
		/// (не Problem), заказ в статусе AutoOrderDeductionFunds и без проблемы со списанием
		/// (OnlineOrderPaymentStatus != Paid и != AutoOrderPaymentProblem),
		/// дата доставки в горизонте [today, today + candidateHorizonDays дней].
		/// today должен быть датой в московском времени (ТЗ 5904).
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="candidateHorizonDays">горизонт выборки в днях от today</param>
		/// <param name="today">текущая дата в московском времени</param>
		/// <returns></returns>
		IEnumerable<int> GetOnlineOrderIdsForAutoCharge(IUnitOfWork uow, int candidateHorizonDays, DateTime today);
	}
}
