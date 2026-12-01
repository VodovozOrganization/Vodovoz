using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using QS.DomainModel.Entity;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Domain.Sale
{
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Промонаборы шаблонов автозаказов",
		Nominative = "Промонабор шаблона автозаказа",
		Prepositional = "Промонаборе шаблона автозаказа",
		PrepositionalPlural = "Промонаборах шаблонов автозаказов"
	)]
	[HistoryTrace]
	public class OnlineOrderTemplatePromoSet : OnlineOrderTemplateItemBase, IDomainObject, IApplyDiscountReasonItem
	{
		private decimal _count;
		private decimal _price;
		private int _templateId;
		private PromotionalSet _promoSet;
		private PersonalDiscount _personalDiscount;
		private IObservableList<DiscountReasonBase> _discountReasons = new ObservableList<DiscountReasonBase>();

		protected OnlineOrderTemplatePromoSet() { }

		public virtual int Id { get; set; }

		/// <summary>
		/// Идентификатор шаблона автозаказа
		/// </summary>
		[Display(Name = "Идентификатор шаблона автозаказа")]
		public virtual int TemplateId
		{
			get => _templateId;
			set => SetField(ref _templateId, value);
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
		public virtual decimal Count
		{
			get => _count;
			protected set => SetField(ref _count, value);
		}

		/// <summary>
		/// Промонабор
		/// </summary>
		[Display(Name = "Промонабор")]
		public virtual PromotionalSet PromoSet
		{
			get => _promoSet;
			set => SetField(ref _promoSet, value);
		}
		
		/// <summary>
		/// Основания скидок на товар
		/// </summary>
		[Display(Name = "Основания скидок на товар")]
		public virtual IObservableList<DiscountReasonBase> DiscountReasons
		{
			get => _discountReasons;
			set => SetField(ref _discountReasons, value);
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

		/// <summary>
		/// Название промонабора
		/// </summary>
		public virtual string PromoSetName => PromoSet?.Name;
		
		/// <summary>
		/// Сумма по сохраненным параметрам
		/// </summary>
		[PropertyChangedAlso(nameof(Price))]
		[PropertyChangedAlso(nameof(Count))]
		public virtual decimal Sum => Math.Round(Price * Count - MoneyDiscount, 2);

		/// <inheritdoc/>
		public virtual decimal CurrentRawPrice => PromoSet?.SumWithoutDiscount() ?? 0m;

		/// <inheritdoc/>
		IEnumerable<DiscountReasonBase> IDiscountReasons.DiscountReasons => DiscountReasons;

		#region IApplyDiscountReasonItem implementation

		public virtual bool IsFixedPrice => false;
		public virtual Nomenclature Nomenclature => null;

		public virtual decimal CurrentCount => Count;

		public virtual IDiscountValue DiscountData => DiscountValue.Create(IsDiscountInMoney, PercentDiscount, MoneyDiscount);

		IList<DiscountReasonBase> IApplyDiscountReasonItem.DiscountReasons => DiscountReasons;

		public virtual void SetDiscount(IDiscountValue discountValue)
		{
			IsDiscountInMoney = discountValue.IsDiscountMoney;
			MoneyDiscount = discountValue.DiscountMoney;
			PercentDiscount = discountValue.Discount;
		}

		#endregion

		public static OnlineOrderTemplatePromoSet Create(
			int templateId,
			decimal count,
			decimal price,
			PromotionalSet promoSet,
			PersonalDiscount personalDiscount,
			IList<DiscountReasonBase> discountReasons = null
		)
		{
			var onlinePromoSet = new OnlineOrderTemplatePromoSet
			{
				Count = count,
				Price = price,
				TemplateId = templateId,
				PromoSet = promoSet,
				PersonalDiscount = personalDiscount,
			};

			if(discountReasons == null || !discountReasons.Any())
			{
				return onlinePromoSet;
			}

			foreach(var discountReason in discountReasons)
			{
				onlinePromoSet.DiscountReasons.Add(discountReason);
			}

			return onlinePromoSet;
		}
		
		/// <inheritdoc/>
		public override decimal CalculatedSum => Math.Round(CalculatedPrice * Count - MoneyDiscount, 2);

		public override bool CanEditPrice { get; set; }
	}
}
