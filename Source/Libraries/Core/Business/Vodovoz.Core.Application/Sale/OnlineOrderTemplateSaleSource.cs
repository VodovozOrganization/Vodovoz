using System;
using System.Collections.Generic;
using QS.DomainModel.Entity;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.Extensions;

namespace Vodovoz.Core.Application.Sale
{
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Шаблоны автозаказов с ИПЗ",
		Nominative = OnlineOrderTemplate.TemplateTitle,
		Prepositional = "Шаблонe автозаказа с ИПЗ",
		PrepositionalPlural = "Шаблонах автозаказов с ИПЗ"
	)]
	public class OnlineOrderTemplateSaleSource : ITemplateSaleSource
	{
		public int Id { get; private set; }
		public IEnumerable<ISaleItem> SaleItems { get; private set; }
		public IEnumerable<OnlineOrderTemplatePromoSet> PromoSets { get; private set; }
		public IEnumerable<OnlineOrderTemplateFreeRentPackage> FreeRentPackages { get; private set; }
		public Employee Author { get; private set; }
		public DeliveryPoint DeliveryPoint { get; private set; }
		public bool IsSelfDelivery { get; private set; }
		public Counterparty Counterparty { get; private set; }
		public PaymentType? PaymentType { get; private set; }
		public DateTime? DeliveryDate { get; private set; }
		
		public bool IsLoadedFrom1C => false;
		
		/// <summary>
		/// Есть ли залоги
		/// </summary>
		public bool HasDeposits => false;
		
		/// <summary>
		/// Есть ли позиции, кроме платной доставки.
		/// Т.к. это булево нужно для проверки добавления залогов, то ставим false
		/// </summary>
		public bool HasNonPaidDeliveries => false;
		public bool HasPermissionsForAlternativePrice { get; private set; }

		public static OnlineOrderTemplateSaleSource Create(
			OnlineOrderTemplate template,
			DateTime deliveryDate,
			Employee author,
			Counterparty counterparty,
			DeliveryPoint deliveryPoint,
			IEnumerable<ISaleItem> saleItems,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages,
			bool hasPermissionsForAlternativePrice = false
			)
		{
			return new OnlineOrderTemplateSaleSource
			{
				Id = template.Id,
				Author = author,
				Counterparty = counterparty,
				DeliveryPoint = deliveryPoint,
				PaymentType = template.PaymentType.ToOrderPaymentType(),
				IsSelfDelivery = false,
				HasPermissionsForAlternativePrice = hasPermissionsForAlternativePrice,
				SaleItems = saleItems,
				PromoSets = promoSets,
				FreeRentPackages = freeRentPackages,
				DeliveryDate = deliveryDate
			};
		}
	}
}
