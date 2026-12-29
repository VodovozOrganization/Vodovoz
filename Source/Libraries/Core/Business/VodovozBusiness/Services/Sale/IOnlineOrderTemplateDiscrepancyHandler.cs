using System.Collections.Generic;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Domain.Client;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Services.Sale
{
	public interface IOnlineOrderTemplateDiscrepancyHandler
	{
		/// <summary>
		/// Проверка расхождений в шаблоне автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="saleItems">Все позиции на продажу</param>
		/// <param name="promoSets">Промонаборы</param>
		/// <param name="rentPackages">Пакеты аренды</param>
		/// <param name="deliveryPoint">Точка доставки</param>
		/// <param name="counterparty">Клиент</param>
		/// <param name="hasPermissionsForAlternativePrice">Права на альтернативную цену</param>
		void Analyze(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> rentPackages,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice = false
		);

		/// <summary>
		/// Проверка расхождений в позиции на продажу шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="allSaleItems">Все позиции на продажу</param>
		/// <param name="saleItem">Проверяемая позиция</param>
		/// <param name="deliveryPoint">Точка доставки</param>
		/// <param name="counterparty">Клиент</param>
		/// <param name="hasPermissionsForAlternativePrice">Права на альтернативную цену</param>
		void AnalyzeSaleItem(
			IUnitOfWork uow,
			Source source,
			IEnumerable<OnlineOrderTemplateSaleItem> allSaleItems,
			OnlineOrderTemplateSaleItem saleItem,
			DeliveryPoint deliveryPoint,
			Counterparty counterparty,
			bool hasPermissionsForAlternativePrice);

		/// <summary>
		/// Проверка расхождений в промонаборе шаблона автозаказа:
		/// цена, скидки, архивные причины скидок, недоступность промонабора и его позиций из источника.
		/// Результат сохраняется в статусе промонабора
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="promoSet">Проверяемый промонабор</param>
		void AnalyzePromoSet(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplatePromoSet promoSet
		);

		/// <summary>
		/// Проверка расхождений в пакете аренды шаблона автозаказа:
		/// залог, скидки, архивные причины скидок, недоступность пакета из источника.
		/// Результат сохраняется в статусе пакета аренды
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="source">Источник шаблона</param>
		/// <param name="rentPackage">Проверяемый пакет аренды</param>
		void AnalyzeFreeRentPackage(
			IUnitOfWork uow,
			Source source,
			OnlineOrderTemplateFreeRentPackage rentPackage
		);
	}
}
