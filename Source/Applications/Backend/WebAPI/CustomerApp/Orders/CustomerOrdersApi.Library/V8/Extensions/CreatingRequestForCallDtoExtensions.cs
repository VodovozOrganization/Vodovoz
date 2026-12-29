using System.ComponentModel;
using CustomerOrdersApi.Library.V8.Dto.Orders;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Goods;
using VodovozBusiness.Domain.Sale.RequestsForCall;
using RequestForCallType = CustomerOrdersApi.Library.V8.Dto.Orders.RequestsForCall.RequestForCallType;

namespace CustomerOrdersApi.Library.V8.Extensions
{
	/// <summary>
	/// Расширения для DTO создания заявки на звонок
	/// </summary>
	public static class CreatingRequestForCallDtoExtensions
	{
		/// <summary>
		/// Преобразует DTO в сущность заявки на звонок соответствующего типа
		/// </summary>
		/// <param name="source">Данные заявки на звонок</param>
		/// <param name="nomenclature">Номенклатура, по которой создаётся заявка</param>
		/// <param name="counterparty">Контрагент, по которому создаётся заявка</param>
		/// <returns>Сущность заявки на звонок</returns>
		/// <exception cref="InvalidEnumArgumentException">Передан неизвестный тип заявки на звонок</exception>
		public static RequestForCallBase ToRequestForCall(
			this CreatingRequestForCallDto source,
			Nomenclature nomenclature,
			Counterparty counterparty
			)
		{
			switch(source.Type)
			{
				case RequestForCallType.General:
					return RequestForCall.Create(
						source.Source,
						source.ContactName,
						source.PhoneNumber,
						nomenclature,
						counterparty
					);
				case RequestForCallType.Service:
					return ServiceRequestForCall.Create(
						source.Source,
						source.ContactName,
						source.PhoneNumber,
						nomenclature,
						counterparty
					);
				default:
					throw new InvalidEnumArgumentException(
						$"Неизвестный тип заявки на звонок {source.Type}. Нужно добавить это значение в {nameof(RequestForCallType)} апи заказов");
			}
		}
	}
}
