using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Goods;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Nodes
{
	/// <summary>
	/// Хранит данные шаблонов онлайн-заказов и связанные с ними справочники цен, товаров и промо-наборов.
	/// </summary>
	public class OnlineOrdersTemplatesData
	{
		/// <summary>
		/// Коллекция шаблонов онлайн-заказов.
		/// </summary>
		public IEnumerable<OnlineOrderTemplate> Templates { get; private set; }

		/// <summary>
		/// Справочник фиксированных цен по точкам доставки, сгруппированный по ключу.
		/// </summary>
		public ILookup<int, NomenclatureFixedPrice> DeliveryPointFixedPricesLookup { get; private set; }

		/// <summary>
		/// Справочник фиксированных цен по контрагентам, сгруппированный по ключу.
		/// </summary>
		public ILookup<int, NomenclatureFixedPrice> CounterpartyFixedPricesLookup { get; private set; }

		/// <summary>
		/// Справочник товаров в шаблонах продаж, сгруппированный по ключу.
		/// </summary>
		public ILookup<int, OnlineOrderTemplateSaleItem> SaleItemsLookup { get; private set; }

		/// <summary>
		/// Справочник промо-наборов в шаблонах, сгруппированный по ключу.
		/// </summary>
		public ILookup<int, OnlineOrderTemplatePromoSet> PromoSetsLookup { get; private set; }

		/// <summary>
		/// Справочник пакетов бесплатной аренды в шаблонах, сгруппированный по ключу.
		/// </summary>
		public ILookup<int, OnlineOrderTemplateFreeRentPackage> RentPackagesLookup { get; private set; }

		/// <summary>
		/// Создаёт экземпляр класса с данными шаблонов онлайн-заказов и связанных справочников.
		/// </summary>
		/// <param name="templates">Коллекция шаблонов онлайн-заказов.</param>
		/// <param name="deliveryPointFixedPrices">Фиксированные цены по точкам доставки.</param>
		/// <param name="counterpartyFixedPrices">Фиксированные цены по контрагентам.</param>
		/// <param name="saleItemsLookup">Товары в шаблонах продаж.</param>
		/// <param name="promoSetsLookup">Промо-наборы в шаблонах.</param>
		/// <param name="rentPackagesLookup">Пакеты бесплатной аренды в шаблонах.</param>
		/// <returns>Экземпляр <see cref="OnlineOrdersTemplatesData"/> с заполненными данными.</returns>
		public static OnlineOrdersTemplatesData Create(
			IEnumerable<OnlineOrderTemplate> templates,
			ILookup<int, NomenclatureFixedPrice> deliveryPointFixedPrices,
			ILookup<int, NomenclatureFixedPrice> counterpartyFixedPrices,
			ILookup<int, OnlineOrderTemplateSaleItem> saleItemsLookup,
			ILookup<int, OnlineOrderTemplatePromoSet> promoSetsLookup,
			ILookup<int, OnlineOrderTemplateFreeRentPackage> rentPackagesLookup
			)
		{
			return new OnlineOrdersTemplatesData
			{
				Templates = templates,
				DeliveryPointFixedPricesLookup = deliveryPointFixedPrices,
				CounterpartyFixedPricesLookup = counterpartyFixedPrices,
				SaleItemsLookup = saleItemsLookup,
				PromoSetsLookup = promoSetsLookup,
				RentPackagesLookup = rentPackagesLookup
			};
		}
	}
}
