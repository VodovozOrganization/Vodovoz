using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Client;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Services.Sale
{
	public interface IOnlineOrderTemplateSaleItemsDiscrepancyHandler
	{
		/// <summary>
		/// Анализ расхождений в позициц на продажу шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="saleItems">Все позиции на продажу</param>
		/// <param name="deliveryPoint">Точка доставки</param>
		/// <param name="counterparty">Клиент</param>
		/// <param name="hasPermissionsForAlternativePrice">Права на альтернативную цену</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
		);
	}
}
