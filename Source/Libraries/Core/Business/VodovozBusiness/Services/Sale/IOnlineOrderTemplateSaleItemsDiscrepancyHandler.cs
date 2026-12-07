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
		/// Анализ расхождений в позициях на продажу шаблона автозаказа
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

		/// <summary>
		/// Анализ расхождений в позиции на продажу шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="allSaleItems">Все позиции на продажу</param>
		/// <param name="saleItem">Проверяемая позиция</param>
		/// <param name="deliveryPoint">Точка доставки</param>
		/// <param name="counterparty">Клиент</param>
		/// <param name="hasPermissionsForAlternativePrice">Права на альтернативную цену</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> allSaleItems,
			OnlineOrderTemplateSaleItem saleItem,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
		);
	}
}
