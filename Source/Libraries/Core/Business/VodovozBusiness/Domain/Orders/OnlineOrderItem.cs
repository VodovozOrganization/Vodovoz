using QS.DomainModel.Entity;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Domain.Goods;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Domain.Orders
{
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "Строки онлайн заказа",
		Nominative = "Строка онлайн заказа",
		Prepositional = "Строке онлайн заказа",
		PrepositionalPlural = "Строках онлайн заказа"
	)]
	[HistoryTrace]
	public class OnlineOrderItem :
		PropertyChangedBase,
		IDomainObject,
		IProduct,
		IApplyDiscountReasonItem
	{
		private int? _nomenclatureId;
		private decimal _price;
		private bool _isDiscountInMoney;
		private bool _isFixedPrice;
		private decimal _percentDiscount;
		private decimal _moneyDiscount;
		private int? _promoSetId;
		private bool _giftItem;
		private OnlineOrder _onlineOrder;
		private decimal _count = -1;
		private Nomenclature _nomenclature;
		private PromotionalSet _promoSet;
		private IObservableList<DiscountReasonBase> _discountReasons = new ObservableList<DiscountReasonBase>();
		private decimal _discountPercentFromDiscountReasons;
		private decimal _discountMoneyFromDiscountReasons;
		private bool _isDiscountInMoneyFromDiscountReasons;
		private int _bonusesWrittenOff;
		private decimal _currentSum;
		private decimal? _priceWithoutBonuses;

		protected OnlineOrderItem() { }

		public virtual int Id { get; set; }
		
		[Display(Name = "Онлайн заказ")]
		public virtual OnlineOrder OnlineOrder
		{
			get => _onlineOrder;
			set => SetField(ref _onlineOrder, value);
		}
		
		[Display(Name = "Id номенклатуры")]
		public virtual int? NomenclatureId
		{
			get => _nomenclatureId;
			set => SetField(ref _nomenclatureId, value);
		}
		
		[Display(Name = "Цена")]
		public virtual decimal Price
		{
			get => _price;
			set => SetField(ref _price, value);
		}

		[Display(Name = "Скидка в деньгах")]
		public virtual bool IsDiscountInMoney
		{
			get => _isDiscountInMoney;
			set => SetField(ref _isDiscountInMoney, value);
		}
		
		[Display(Name = "Фикса")]
		public virtual bool IsFixedPrice
		{
			get => _isFixedPrice;
			set => SetField(ref _isFixedPrice, value);
		}

		[Display(Name = "Скидка в процентах")]
		public virtual decimal PercentDiscount
		{
			get => _percentDiscount;
			set => SetField(ref _percentDiscount, value);
		}
		
		[Display(Name = "Скидка в деньгах")]
		public virtual decimal MoneyDiscount
		{
			get => _moneyDiscount;
			set => SetField(ref _moneyDiscount, value);
		}
		
		[Display(Name = "Id промонабора")]
		public virtual int? PromoSetId
		{
			get => _promoSetId;
			set => SetField(ref _promoSetId, value);
		}

		[Display(Name = "Номенклатура")]
		public virtual Nomenclature Nomenclature
		{
			get => _nomenclature;
			protected set => SetField(ref _nomenclature, value);
		}

		[Display(Name = "Добавлено из промонабора")]
		public virtual PromotionalSet PromoSet
		{
			get => _promoSet;
			set => SetField(ref _promoSet, value);
		}

		[Display(Name = "Количество")]
		public virtual decimal Count
		{
			get => _count;
			protected set => SetField(ref _count, value);
		}

		/// <summary>
		/// Основания скидок на товар
		/// </summary>
		[Display(Name = "Основания скидки на товар")]
		public virtual IObservableList<DiscountReasonBase> DiscountReasons
		{
			get => _discountReasons;
			set => SetField(ref _discountReasons, value);
		}

		/// <summary>
		/// Сумма скидок из всех полученных оснований, приведенная к деньгам
		/// </summary>
		[Display(Name = "Сумма скидок из всех полученных оснований, приведенная к деньгам")]
		public virtual decimal DiscountMoneyFromDiscountReasons
		{
			get => _discountMoneyFromDiscountReasons;
			set => SetField(ref _discountMoneyFromDiscountReasons, value);
		}

		/// <summary>
		/// Сумма скидок из всех полученных оснований, приведенная к процентам
		/// </summary>
		[Display(Name = "Сумма скидок из всех полученных оснований, приведенная к процентам")]
		public virtual decimal DiscountPercentFromDiscountReasons
		{
			get => _discountPercentFromDiscountReasons;
			set => SetField(ref _discountPercentFromDiscountReasons, value);
		}

		/// <summary>
		/// Есть ли среди оснований скидки на товар те, которые имеют тип скидки в деньгах
		/// </summary>
		[Display(Name = "Есть ли среди оснований скидки на товар те, которые имеют тип скидки в деньгах")]
		public virtual bool IsDiscountInMoneyFromDiscountReasons
		{
			get => _isDiscountInMoneyFromDiscountReasons;
			set => SetField(ref _isDiscountInMoneyFromDiscountReasons, value);
		}

		[Display(Name = "Бонусы, списанные на позицию")]
		public virtual int BonusesWrittenOff
		{
			get => _bonusesWrittenOff;
			set => SetField(ref _bonusesWrittenOff, value);
		}

		/// <summary>
		/// Цена с учетом всех скидок ERP, но без списания бонусов
		/// </summary>
		[Display(Name = "Цена без списания бонусов")]
		public virtual decimal? PriceWithoutBonuses
		{
			get => _priceWithoutBonuses;
			set => SetField(ref _priceWithoutBonuses, value);
		}

		[Display(Name = "Сумма позиции после скидок")]
		public virtual decimal CurrentSum
		{
			get => _currentSum;
			set => SetField(ref _currentSum, value);
		}

		[Display(Name = "Количество из промонабора")]
		public virtual decimal CountFromPromoSet { get; set; }
		
		[Display(Name = "Цена в ДВ")]
		public virtual decimal NomenclaturePrice { get; set; }
		
		[Display(Name = "Скидка из промонабора")]
		public virtual decimal DiscountFromPromoSet { get; set; }
		
		[Display(Name = "Тип скидки из промонабора")]
		public virtual bool IsDiscountInMoneyFromPromoSet { get; set; }
		
		[Display(Name = "Тип ошибки валидации онлайн товара")]
		public virtual OnlineOrderErrorState? OnlineOrderErrorState { get; set; }

		[Display(Name = "Подарок")]
		public virtual bool GiftItem
		{
			get => _giftItem;
			set => SetField(ref _giftItem, value);
		}

		#region IApplyDiscountReasonItem implementation

		public virtual IDiscountValue DiscountData => DiscountValue.Create(IsDiscountInMoney, PercentDiscount, MoneyDiscount);
		
		public virtual PersonalDiscount PersonalDiscount
		{
			get => null;
			set => throw new NotImplementedException("Нельзя устанавливать персональную скидку в онлайн заказе");
		}

		IList<DiscountReasonBase> IApplyDiscountReasonItem.DiscountReasons => DiscountReasons;
		
		public virtual void SetDiscount(IDiscountValue discountValue)
		{
			throw new NotImplementedException("Нельзя устанавливать скидку в онлайн заказе");
		}

		#endregion
		
		#region ICount implementation

		decimal ISetCount.Count
		{
			get => Count;
			set
			{
				if(Count == value)
				{
					return;
				}
        		
				Count = value;
				OnPropertyChanged();
			}
		}
		
		#endregion

		#region ISaleItem implementation
		
		IEnumerable<DiscountReasonBase> IDiscountReasons.DiscountReasons => DiscountReasons;

		public virtual bool IsAlternativePrice
		{
			get => false;
			set => throw new InvalidOperationException("У позиции онлайн заказа нет альтернативной цены!");
		}
		
		public virtual bool IsUserPrice
		{
			get => false;
			set => throw new InvalidOperationException("У позиции онлайн заказа нет пользовательской цены!");
		}
		
		#endregion

		public virtual decimal GetDiscount => IsDiscountInMoney ? MoneyDiscount : PercentDiscount;

		/// <summary>
		/// Суммарное значение скидок из всех оснований скидки на товар
		/// Если среди скидок на товар были скидки в деньгах, то все скидки приводятся к деньгам и суммируются
		/// Если все скидки в процентах, то суммируются все проценты
		/// </summary>
		public virtual decimal GetDiscountFromDiscountReasons => IsDiscountInMoneyFromDiscountReasons ? DiscountMoneyFromDiscountReasons : DiscountPercentFromDiscountReasons;
		public virtual decimal Sum => Math.Round(Price * Count - MoneyDiscount, 2);
		public virtual decimal ActualSum => Math.Round(Sum - BonusesWrittenOff, 2);
		public virtual decimal CurrentCount => Count;
		public virtual decimal CurrentRawPrice => Price * CurrentCount;

		/// <summary>
		/// Наименования оснований скидки через запятую
		/// </summary>
		public virtual string DiscountReasonsNames =>
			string.Join(", ", DiscountReasons.Select(x => x.Name));

		[Obsolete("В сигнатуре передается одно основание скидки, нужно использовать другой метод Create()")]
		public static OnlineOrderItem Create(
			int? nomenclatureId,
			decimal count,
			bool isDiscountInMoney,
			bool isFixedPrice,
			decimal discount,
			decimal price,
			int? promoSetId,
			DiscountReasonBase discountReason,
			Nomenclature nomenclature,
			PromotionalSet promotionalSet,
			OnlineOrder onlineOrder,
			bool giftItem = false
		)
		{
			return Create(
				nomenclatureId,
				count,
				isDiscountInMoney,
				isFixedPrice,
				discount,
				price,
				promoSetId,
				new List<DiscountReasonBase> { discountReason },
				nomenclature,
				promotionalSet,
				onlineOrder,
				giftItem);
		}
		
		public static OnlineOrderItem Create(
			int? nomenclatureId,
			decimal count,
			bool isDiscountInMoney,
			bool isFixedPrice,
			decimal discount,
			decimal price,
			int? promoSetId,
			IEnumerable<DiscountReasonBase> discountReasons,
			Nomenclature nomenclature,
			PromotionalSet promotionalSet,
			OnlineOrder onlineOrder,
			bool giftItem = false
		)
		{
			var onlineOrderItem = new OnlineOrderItem
			{
				NomenclatureId = nomenclatureId,
				Count = count,
				IsDiscountInMoney = isDiscountInMoney,
				IsFixedPrice = isFixedPrice,
				Price = price,
				PromoSetId = promoSetId,
				Nomenclature = nomenclature,
				PromoSet = promotionalSet,
				OnlineOrder = onlineOrder,
				GiftItem = giftItem
			};

			if(discountReasons != null)
			{
				foreach(var reason in discountReasons)
				{
					if(reason != null)
					{
						onlineOrderItem.DiscountReasons.Add(reason);
					}
				}
			}

			onlineOrderItem.CalculateDiscount(discount);

			return onlineOrderItem;
		}

		public static OnlineOrderItem Create(
			int? nomenclatureId,
			decimal count,
			bool isFixedPrice,
			decimal price,
			decimal currentSum,
			IEnumerable<DiscountReasonBase> discountReasons,
			Nomenclature nomenclature,
			OnlineOrder onlineOrder,
			bool giftItem = false,
			decimal? priceWithoutBonuses = null
		)
		{
			var onlineOrderItem = new OnlineOrderItem
			{
				NomenclatureId = nomenclatureId,
				Count = count,
				IsFixedPrice = isFixedPrice,
				Price = price,
				Nomenclature = nomenclature,
				OnlineOrder = onlineOrder,
				GiftItem = giftItem,
				PriceWithoutBonuses = priceWithoutBonuses
			};
			
			if(discountReasons != null)
			{
				foreach(var reason in discountReasons)
				{
					if(reason != null)
					{
						onlineOrderItem.DiscountReasons.Add(reason);
					}
				}
			}

			var currentPrice = onlineOrderItem.CurrentRawPrice;
			var discountMoney = priceWithoutBonuses.HasValue
				? currentPrice - priceWithoutBonuses.Value * count
				: currentPrice - currentSum;
			onlineOrderItem.IsDiscountInMoney = onlineOrderItem.DiscountReasons.Any(x => x.ValueType == DiscountUnits.money);

			var discount = currentPrice == 0
				? 0m
				: !onlineOrderItem.IsDiscountInMoney
					? 100 * discountMoney / currentPrice
					: discountMoney;

			onlineOrderItem.CalculateDiscount(discount);
			return onlineOrderItem;
		}

		private void CalculateDiscount(decimal discount)
		{
			if(Price * Count == 0)
			{
				MoneyDiscount = 0;
				PercentDiscount = 0;
				return;
			}

			if(IsDiscountInMoney)
			{
				MoneyDiscount = discount > Price * Count ? Price * Count : (discount < 0 ? 0 : discount);
				PercentDiscount = (100 * MoneyDiscount) / (Price * Count);
			}
			else
			{
				PercentDiscount = discount > 100 ? 100 : (discount < 0 ? 0 : discount);
				MoneyDiscount = Price * Count * PercentDiscount / 100;
			}

			var currentPrice = CurrentRawPrice;
			var totalDiscountMoney = CalculateTotalDiscountInMoneyFromAddedReasons();

			DiscountMoneyFromDiscountReasons =
				DiscountReasons.All(x => x.ValueType == DiscountUnits.money)
				? DiscountReasons.Sum(x => x.Value)
				: totalDiscountMoney;

			DiscountPercentFromDiscountReasons =
				DiscountReasons.All(x => x.ValueType == DiscountUnits.percent)
				? DiscountReasons.Sum(x => x.Value)
				: currentPrice > 0 ? (100 * totalDiscountMoney) / currentPrice : 0;

			IsDiscountInMoneyFromDiscountReasons = DiscountReasons.Any(x => x.ValueType == DiscountUnits.money);
		}

		private decimal CalculateTotalDiscountInMoneyFromAddedReasons()
		{
			decimal currentPrice = CurrentRawPrice;

			decimal totalPercentDiscount = 0;
			decimal totalMoneyDiscount = 0;

			foreach(var reason in DiscountReasons)
			{
				if(reason.ValueType == DiscountUnits.money)
				{
					totalMoneyDiscount += reason.Value;
				}
				else
				{
					totalPercentDiscount += reason.Value;
				}
			}

			decimal discountFromPercent = currentPrice * (totalPercentDiscount / 100);
			decimal totalDiscountMoney = discountFromPercent + totalMoneyDiscount;

			return totalDiscountMoney;
		}
	}
}
