using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;
using QS.HistoryLog;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Domain.Sale
{
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Пакеты бесплатной аренды шаблонов автозаказов",
		Nominative = "Пакет бесплатной аренды шаблона автозаказа",
		Prepositional = "Пакете бесплатной аренды шаблона автозаказа",
		PrepositionalPlural = "Пакетах бесплатной аренды шаблонов автозаказов"
	)]
	[HistoryTrace]
	public class OnlineOrderTemplateFreeRentPackage : OnlineOrderTemplateItemBase, IDomainObject, IApplyDiscountReasonItem
	{
		private FreeRentPackage _freeRentPackage;
		private int _count;
		private decimal _price;
		private int _templateId;
		private PersonalDiscount _personalDiscount;

		protected OnlineOrderTemplateFreeRentPackage() { }
		
		/// <summary>
		/// Идентификатор
		/// </summary>
		public virtual int Id { get; set; }
		
		/// <summary>
		/// Идентификатор шаблона
		/// </summary>
		[Display(Name = "Идентификатор шаблона")]
		public virtual int TemplateId
		{
			get => _templateId;
			set => SetField(ref _templateId, value);
		}
		
		/// <summary>
		/// Бесплатный пакет аренды
		/// </summary>
		[Display(Name = "Пакет аренды")]
		public virtual FreeRentPackage FreeRentPackage
		{
			get => _freeRentPackage;
			set => SetField(ref _freeRentPackage, value);
		}
		
		/// <summary>
		/// Цена
		/// </summary>
		[Display(Name = "Цена")]
		public virtual decimal Price
		{
			get => _price;
			set => SetField(ref _price, value);
		}
		
		/// <summary>
		/// Количество
		/// </summary>
		[Display(Name = "Количество")]
		public virtual int Count
		{
			get => _count;
			set => SetField(ref _count, value);
		}
		
		/// <summary>
		/// Персональная скидка
		/// </summary>
		[Display(Name = "Персональная скидка")]
		public virtual PersonalDiscount PersonalDiscount
		{
			get => _personalDiscount;
			set => SetField(ref _personalDiscount, value);
		}
		
		[Display(Name = "Цена аренды из ДВ")]
		public virtual decimal FreeRentPackagePriceFromProgram { get; set; }

		public virtual decimal CurrentRawPrice => Count * Price;
		
		/// <summary>
		/// Сумма по сохраненным параметрам
		/// </summary>
		[PropertyChangedAlso(nameof(Price))]
		[PropertyChangedAlso(nameof(Count))]
		public virtual decimal Sum => Math.Round(Price * Count - MoneyDiscount, 2);

		public virtual string FreeRentPackageName => FreeRentPackage?.Name;
		
		#region IApplyDiscountReasonItem implementation

		public virtual bool IsFixedPrice => false;
		public virtual Nomenclature Nomenclature => null;
		public virtual PromotionalSet PromoSet => null;
		public virtual decimal CurrentCount => Count;
		public virtual IDiscountValue DiscountData => DiscountValue.Create(IsDiscountInMoney, PercentDiscount, MoneyDiscount);

		IList<DiscountReasonBase> IApplyDiscountReasonItem.DiscountReasons => DiscountReasons;
		IEnumerable<DiscountReasonBase> IDiscountReasons.DiscountReasons => DiscountReasons;

		public virtual void SetDiscount(IDiscountValue discountValue)
		{
			IsDiscountInMoney = discountValue.IsDiscountMoney;
			MoneyDiscount = discountValue.DiscountMoney;
			PercentDiscount = discountValue.Discount;
		}

		#endregion

		public static OnlineOrderTemplateFreeRentPackage Create(
			int templateId,
			int count,
			decimal price,
			FreeRentPackage rentPackage)
		{
			return new OnlineOrderTemplateFreeRentPackage
			{
				Count = count,
				Price = price,
				FreeRentPackage = rentPackage,
				TemplateId = templateId
			};
		}
		
		/// <inheritdoc/>
		public override decimal CalculatedSum => Math.Round(CalculatedPrice * Count - MoneyDiscount, 2);

		public override bool CanEditPrice { get; set; }
	}
}
