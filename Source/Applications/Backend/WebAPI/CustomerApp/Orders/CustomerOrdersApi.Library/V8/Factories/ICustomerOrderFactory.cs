using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CustomerOrdersApi.Library.V8.Dto.Orders;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Mango;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;

namespace CustomerOrdersApi.Library.V8.Factories
{
	/// <summary>
	/// Фабрика DTO заказов
	/// </summary>
	public interface ICustomerOrderFactory
	{
		/// <summary>
		/// Формирует детальную информацию о заказе
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="order">ERP-заказ</param>
		/// <param name="orderRating">Оценка заказа</param>
		/// <param name="timers">Настройки таймеров онлайн-заказа</param>
		/// <param name="onlineOrder">Онлайн-заказ</param>
		/// <param name="ratingAvailableFrom">Дата, с которой доступна оценка заказа</param>
		/// <param name="establishedRoute">Установлен ли маршрут курьера</param>
		/// <param name="isOrderWasSelectedAsNext">Выбран ли заказ следующим адресом маршрута</param>
		/// <param name="driversCoordinatesLastUpdateTime">Время последнего обновления координат водителя</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Детальная информация о заказе</returns>
		Task<DetailedOrderInfoDto> CreateDetailedOrderInfo(
			IUnitOfWork uow,
			Order order,
			OrderRating orderRating,
			OnlineOrderTimers timers,
			OnlineOrder onlineOrder,
			DateTime ratingAvailableFrom,
			bool establishedRoute,
			bool isOrderWasSelectedAsNext,
			DateTime? driversCoordinatesLastUpdateTime,
			CancellationToken cancellationToken
			);

		/// <summary>
		/// Формирует детальную информацию об онлайн-заказе
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="onlineOrder">Онлайн-заказ</param>
		/// <param name="orderRating">Оценка заказа</param>
		/// <param name="timers">Настройки таймеров онлайн-заказа</param>
		/// <param name="orderId">Идентификатор связанного ERP-заказа, если есть</param>
		/// <param name="ratingAvailableFrom">Дата, с которой доступна оценка заказа</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Детальная информация о заказе</returns>
		Task<DetailedOrderInfoDto> CreateDetailedOrderInfo(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			OrderRating orderRating,
			OnlineOrderTimers timers,
			int? orderId,
			DateTime ratingAvailableFrom,
			CancellationToken cancellationToken
			);

		/// <summary>
		/// Формирует информацию об активном заказе
		/// </summary>
		/// <param name="orderDto">Информация о заказе</param>
		/// <param name="establishedRoute">Установлен ли маршрут курьера</param>
		/// <param name="isOrderWasSelectedAsNext">Выбран ли заказ следующим адресом маршрута</param>
		/// <param name="driversCoordinatesLastUpdateTime">Время последнего обновления координат водителя</param>
		/// <returns>Информация об активном заказе</returns>
		ActiveOrderDto CreateActiveOrderInfo(
			OrderDto orderDto,
			bool establishedRoute,
			bool isOrderWasSelectedAsNext,
			DateTime? driversCoordinatesLastUpdateTime
			);

		/// <summary>
		/// Преобразует причины оценки заказа в DTO
		/// </summary>
		/// <param name="orderRatingReasons">Причины оценки заказа</param>
		/// <returns>DTO причин оценки заказа</returns>
		IEnumerable<OrderRatingReasonDto> GetOrderRatingReasonDtos(IEnumerable<OrderRatingReason> orderRatingReasons);
	}
}
