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
		/// Проверка заказа на возможного халявщика
		/// Самовывоз проверяется внутри метода и возвращает failure
		/// </summary>
		/// <param name="request">Данные заказа для проверки</param>
		/// <returns>
		/// <see cref="Result.IsSuccess"/> — можно применять промонабор;
		/// <see cref="Result.Failure(Error)"/> — есть признаки халявщика или жёсткий запрет
		/// </returns>
		Result CheckFreeLoaderOrder(FreeLoaderCheckRequest request);

		/// <summary>
		/// Можно ли подтвердить оператором результат проверки
		/// </summary>
		/// <param name="result">Результат <see cref="CheckFreeLoaderOrder"/></param>
		/// <returns>
		/// <c>true</c> — результат можно подтвердить (успех или мягкое предупреждение);
		/// <c>false</c> — жёсткий запрет, подтверждение невозможно
		/// </returns>
		bool CanOverride(Result result);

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
