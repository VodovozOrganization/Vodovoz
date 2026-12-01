using System.Collections.Generic;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Logistic;
using VodovozBusiness.Domain.Sale;

namespace VodovozBusiness.Nodes
{
	/// <summary>
	/// Данные сохранённого шаблона онлайн-заказа
	/// </summary>
	public class SavedOnlineOrderTemplateData
	{
		/// <summary>
		/// Шаблон онлайн-заказа
		/// </summary>
		public OnlineOrderTemplate Template { get; private set; }

		/// <summary>
		/// Автор шаблона
		/// </summary>
		public Employee Author { get; private set; }

		/// <summary>
		/// График доставки
		/// </summary>
		public DeliverySchedule DeliverySchedule { get; private set; }

		/// <summary>
		/// Контрагент
		/// </summary>
		public Counterparty Counterparty { get; private set; }

		/// <summary>
		/// Точка доставки
		/// </summary>
		public DeliveryPoint DeliveryPoint { get; private set; }

		/// <summary>
		/// Позиции продажи (товары)
		/// </summary>
		public IEnumerable<OnlineOrderTemplateSaleItem> SaleItems { get; private set; }

		/// <summary>
		/// Наборы промоакций
		/// </summary>
		public IEnumerable<OnlineOrderTemplatePromoSet> PromoSets { get; private set; }

		/// <summary>
		/// Пакеты бесплатной аренды
		/// </summary>
		public IEnumerable<OnlineOrderTemplateFreeRentPackage> FreeRentPackages { get; private set; }

		public static SavedOnlineOrderTemplateData Create(
			OnlineOrderTemplate template,
			Employee author,
			DeliverySchedule deliverySchedule,
			Counterparty counterparty,
			DeliveryPoint deliveryPoint,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages)
		{
			return new SavedOnlineOrderTemplateData
			{
				Template = template,
				Author = author,
				DeliverySchedule = deliverySchedule,
				Counterparty = counterparty,
				DeliveryPoint = deliveryPoint,
				SaleItems = saleItems,
				PromoSets = promoSets,
				FreeRentPackages = freeRentPackages
			};
		}
	}
}
