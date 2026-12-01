using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using QS.DomainModel.Entity;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Domain.Sale
{
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Продаваемые позиции автозаказов с ИПЗ",
		Nominative = "Продаваемая позиция автозаказа с ИПЗ",
		Prepositional = "Продаваемой позиции автозаказа с ИПЗ",
		PrepositionalPlural = "Продаваемых позициях автозаказов с ИПЗ"
	)]
	[HistoryTrace]
	public class OnlineOrderTemplateSaleItem : OnlineOrderTemplateItemBase, IDomainObject, ISaleItem, IApplyDiscountReasonItem
	{
		private decimal _price;
		private int _templateId;
		private decimal _count;
		private Nomenclature _nomenclature;
		private PersonalDiscount _personalDiscount;
		private bool _isUserPrice;
		private bool _isFixedPrice;

		protected OnlineOrderTemplateSaleItem()
		{
		}

		public virtual int Id { get; set; }

		/// <summary>
		/// Шаблон автозаказа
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
		/// Номенклатура
		/// </summary>
		[Display(Name = "Номенклатура")]
		public virtual Nomenclature Nomenclature
		{
			get => _nomenclature;
			protected set => SetField(ref _nomenclature, value);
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

		IList<DiscountReasonBase> IApplyDiscountReasonItem.DiscountReasons => DiscountReasons;
		
		public virtual void SetDiscount(IDiscountValue discountValue)
		{
			IsDiscountInMoney = discountValue.IsDiscountMoney;
			MoneyDiscount = discountValue.DiscountMoney;
			PercentDiscount = discountValue.Discount;
		}

		public virtual decimal CurrentCount => Count;
		public virtual IDiscountValue DiscountData => DiscountValue.Create(IsDiscountInMoney, PercentDiscount, MoneyDiscount);

		/// <summary>
		/// Пользовательская цена
		/// </summary>
		[Display(Name = "Пользовательская цена")]
		public virtual bool IsUserPrice
		{
			get => _isUserPrice;
			set => SetField(ref _isUserPrice, value);
		}

		/// <summary>
		/// Фикса
		/// </summary>
		[Display(Name = "Фикса")]
		public virtual bool IsFixedPrice
		{
			get => _isFixedPrice;
			set => SetField(ref _isFixedPrice, value);
		}

		/// <summary>
		/// Альтернативная цена
		/// </summary>
		[Display(Name = "Альтернативная цена")]
		public virtual bool IsAlternativePrice { get; set; }

		/// <summary>
		/// Сумма по сохраненным параметрам
		/// </summary>
		[PropertyChangedAlso(nameof(Price))]
		[PropertyChangedAlso(nameof(Count))]
		public virtual decimal Sum => Math.Round(Price * Count - MoneyDiscount, 2);

		public virtual PromotionalSet PromoSet => null;

		public virtual decimal CurrentRawPrice => Price * Count;

		public static OnlineOrderTemplateSaleItem Create(
			int templateId,
			NewSaleItem newSaleItem,
			PersonalDiscount personalDiscount = null
		)
		{
			var templateSaleItem = new OnlineOrderTemplateSaleItem
			{
				Count = newSaleItem.Count,
				Price = newSaleItem.PriceData.Price,
				Nomenclature = newSaleItem.Nomenclature,
				TemplateId = templateId,
				PersonalDiscount = personalDiscount
			};

			if(newSaleItem.DiscountReasons != null && newSaleItem.DiscountReasons.Any())
			{
				foreach(var discount in newSaleItem.DiscountReasons)
				{
					templateSaleItem.DiscountReasons.Add(discount);
				}
			}

			return templateSaleItem;
		}

		public virtual bool IsMasterNomenclature => Nomenclature != null && Nomenclature.Category == NomenclatureCategory.master;

		decimal ISetCount.Count
		{
			get => Count;
			set => Count = value;
		}

		IEnumerable<DiscountReasonBase> IDiscountReasons.DiscountReasons => DiscountReasons;
		
		/// <inheritdoc/>
		[PropertyChangedAlso(nameof(CalculatedPrice))]
		[PropertyChangedAlso(nameof(Count))]
		public override decimal CalculatedSum => Math.Round(CalculatedPrice * Count - MoneyDiscount, 2);
		
		/// <summary>
		/// Можно менять цену
		/// </summary>
		public override bool CanEditPrice { get; set; }

		public virtual string NomenclatureString => Nomenclature != null
			? Nomenclature.Name
			: "не выбрано";
	}
}
