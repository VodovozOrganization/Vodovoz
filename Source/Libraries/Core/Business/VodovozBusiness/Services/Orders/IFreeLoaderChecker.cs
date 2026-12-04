using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Client;

namespace VodovozBusiness.Services.Orders
{
	/// <summary>
	/// Проверки на возможных халявщиков
	/// </summary>
	public interface IFreeLoaderChecker
	{
		/// <summary>
		/// Проверка, можно ли заказать промонабор для новых клиентов на переданный адрес доставки
		/// для указанных телефонных номеров
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="orderId">Номер текущего заказа для исключения из выборки</param>
		/// <param name="isSelfDelivery">Самовывоз или нет</param>
		/// <param name="deliveryPoint">Информация об адресе доставки</param>
		/// <param name="phoneNumbers">Телефоны для проверки в формате XXXXXXXXXX(только цифры)</param>
		/// <returns>
		/// <see cref="Result.IsSuccess"/> - может заказывать промик для новых клиентов,
		/// <see cref="Result.Failure(Error)"/> - нет</returns>
		Result CanOrderPromoSetForNewClients(
			IUnitOfWork uow,
			int orderId,
			bool isSelfDelivery,
			DeliveryPoint deliveryPoint,
			IEnumerable<string> phoneNumbers);

		/// <summary>
		/// Проверка на возможного халявщика для ИПЗ(можно ли заказывать промик для нового клиента).
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="isSelfDelivery">Самовывоз или нет</param>
		/// <param name="counterpartyId">Id клиента</param>
		/// <param name="deliveryPointId">Id точки доставки</param>
		/// <param name="digitsNumber">Номер телефона в любом формате; поиск выполняется по цифрам без +7, 8, 7</param>
		/// <returns>
		/// <see cref="Result.IsSuccess"/> - может заказывать промик для новых клиентов,
		/// <see cref="Result.Failure(Error)"/> - нет</returns>
		Result CanOrderPromoSetForNewClientsFromOnline(
			IUnitOfWork uow,
			bool isSelfDelivery,
			int? counterpartyId,
			int? deliveryPointId,
			string digitsNumber = null);
	}
}
