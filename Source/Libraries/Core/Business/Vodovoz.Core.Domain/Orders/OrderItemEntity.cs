using QS.DomainModel.Entity;
using QS.HistoryLog;
using System;
using System.ComponentModel.DataAnnotations;
using NHibernate;
using Vodovoz.Core.Domain.Attributes;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Domain.Orders
{
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "строки заказа",
		Nominative = "строка заказа")]
	[HistoryTrace]
	public class OrderItemEntity : PropertyChangedBase, IDomainObject, IPrice, IRecalculateTax, IOrderItemWithBonuses
	{
		private int _id;
		private decimal _price;
		private bool _isUserPrice;
		private decimal? _actualCount;
		private decimal? _includeNDS;
		private bool _isDiscountInMoney;
		private decimal _discount;
		private decimal? _originalDiscount;
		private decimal _discountMoney;
		private int _bonusesWrittenOff;
		private decimal? _originalDiscountMoney;
		private decimal _discountByStock;
		private decimal? _valueAddedTax;
		private bool _isAlternativePrice;
		private bool _isFixedPrice;
		private bool _giftItem;
		private int _rentCount;
		private int _rentEquipmentCount;
		private decimal _count = -1;

		private OrderRentType _rentType;
		private OrderItemRentSubType _orderItemRentSubType;

		private OrderEntity _order;
		private OrderItemEntity _copiedFromUndelivery;
		private NomenclatureEntity _nomenclature;

		protected OrderItemEntity()
		{
		}

		#region Свойства

		[Display(Name = "Код")]
		public virtual int Id
		{
			get => _id;
			set => _id = value;
		}

		[Display(Name = "Цена")]
		[OrderTracker1c]
		public virtual decimal Price
		{
			get => _price;
			protected set => SetField(ref _price, value);
		}

		[Display(Name = "Цена установлена пользователем")]
		public virtual bool IsUserPrice
		{
			get => _isUserPrice;
			set => SetField(ref _isUserPrice, value);
		}

		[OrderTracker1c]
		public virtual decimal? ActualCount
		{
			get => _actualCount;
			protected set => SetField(ref _actualCount, value);
		}

		[Display(Name = "Включая НДС")]
		[OrderTracker1c]
		public virtual decimal? IncludeNDS
		{
			get => _includeNDS;
			set => SetField(ref _includeNDS, value);
		}

		[Display(Name = "Скидка деньгами?")]
		public virtual bool IsDiscountInMoney
		{
			get => _isDiscountInMoney;
			protected set => SetField(ref _isDiscountInMoney, value);
		}

		[Display(Name = "Процент скидки на товар")]
		public virtual decimal Discount
		{
			get => _discount;
			protected set => SetField(ref _discount, value);
		}

		[Display(Name = "Процент скидки на товар которая была установлена до отмены заказа")]
		public virtual decimal? OriginalDiscount
		{
			get => _originalDiscount;
			set => SetField(ref _originalDiscount, value);
		}

		[Display(Name = "Скидка на товар в деньгах")]
		public virtual decimal DiscountMoney
		{
			get => _discountMoney;
			protected set => SetField(ref _discountMoney, value);
		}

		[Display(Name = "Скидки на товар которая была установлена до отмены заказа")]
		public virtual decimal? OriginalDiscountMoney
		{
			get => _originalDiscountMoney;
			set => SetField(ref _originalDiscountMoney, value);
		}

		[Display(Name = "Скидка по акции")]
		public virtual decimal DiscountByStock
		{
			get => _discountByStock;
			set => SetField(ref _discountByStock, value);
		}

		[Display(Name = "НДС на момент создания заказа")]
		public virtual decimal? ValueAddedTax
		{
			get => _valueAddedTax;
			set => SetField(ref _valueAddedTax, value);
		}

		[Display(Name = "Альтернативная цена?")]
		public virtual bool IsAlternativePrice
		{
			get => _isAlternativePrice;
			set => SetField(ref _isAlternativePrice, value);
		}

		[Display(Name = "Установлена фиксированная цена?")]
		public virtual bool IsFixedPrice
		{
			get => _isFixedPrice;
			set => SetField(ref _isFixedPrice, value);
		}

		[Display(Name = "Подарок")]
		public virtual bool GiftItem
		{
			get => _giftItem;
			set => SetField(ref _giftItem, value);
		}

		[Display(Name = "Количество")]
		[OrderTracker1c]
		public virtual decimal Count
		{
			get => _count;
			protected set => SetField(ref _count, value);
		}

		#region Аренда

		[Display(Name = "Тип аренды")]
		public virtual OrderRentType RentType
		{
			get => _rentType;
			set => SetField(ref _rentType, value);
		}

		[Display(Name = "Подтип позиции аренды")]
		public virtual OrderItemRentSubType OrderItemRentSubType
		{
			get => _orderItemRentSubType;
			set => SetField(ref _orderItemRentSubType, value);
		}

		[Display(Name = "Количество аренды (дни/месяцы)")]
		public virtual int RentCount
		{
			get => _rentCount;
			protected set => SetField(ref _rentCount, value);
		}

		[Display(Name = "Количество оборудования для аренды")]
		public virtual int RentEquipmentCount
		{
			get => _rentEquipmentCount;
			set => SetField(ref _rentEquipmentCount, value);
		}

		#endregion Аренда

		[Display(Name = "Заказ")]
		public virtual OrderEntity Order
		{
			get => _order;
			set => SetField(ref _order, value);
		}

		public virtual OrderItemEntity CopiedFromUndelivery
		{
			get => _copiedFromUndelivery;
			set => SetField(ref _copiedFromUndelivery, value);
		}

		/// <summary>
		/// Бонусы Mindbox, списанные на строку заказа
		/// </summary>
		[Display(Name = "Списано бонусов")]
		public virtual int BonusesWrittenOff
		{
			get => _bonusesWrittenOff;
			set
			{
				if(SetField(ref _bonusesWrittenOff, value))
				{
					OnPropertyChanged(nameof(ActualSum));
					RecalculateVAT();
					Order?.NotifyOrderItemBonusesChanged();
				}
			}
		}

		[Display(Name = "Номенклатура")]
		public virtual NomenclatureEntity Nomenclature
		{
			get => _nomenclature;
			set => SetField(ref _nomenclature, value);
		}

		#endregion

		#region IRecalculateTax implementation

		public virtual IRecalculateTaxSource RecalculateTaxSource => Order;
		
		IDepositNomenclature IRecalculateTax.Nomenclature => Nomenclature;

		#endregion
		
		#region IOrderSetPrice implementaiton
        
        decimal IPrice.Price
        {
        	get => Price;
        	set
        	{
        		if(Price == value)
        		{
        			return;
        		}
        		
        		Price = value;
        		OnPropertyChanged();
        	} 
        }

        #endregion

		public virtual decimal ReturnedCount => Count - ActualCount ?? 0;

		public virtual bool IsDelivered => ReturnedCount == 0;

		public virtual decimal ManualChangingOriginalDiscount =>
			IsDiscountInMoney ? (OriginalDiscountMoney ?? 0) : (OriginalDiscount ?? 0);
		
		private decimal GetPercentDiscount() => IsDiscountInMoney ? (100 * DiscountMoney) / (Price * CurrentCount) : Discount;

		public virtual decimal CurrentNDS => IncludeNDS ?? 0;
		public virtual decimal PriceWithoutVat => Math.Round((Price * CurrentCount - CurrentNDS - DiscountMoney) / CurrentCount, 2);
		public virtual decimal SumWithoutVat => Math.Round(Price * CurrentCount - CurrentNDS - DiscountMoney, 2);

		public virtual decimal CurrentCount => ActualCount ?? Count;

		public virtual decimal Sum => Math.Round(Price * Count - DiscountMoney, 2);

		/// <summary>
		/// Сумма позиции с учетом списанных бонусов
		/// </summary>
		public virtual decimal ActualSum
		{
			get
			{
				var sum = Math.Round(Price * CurrentCount - DiscountMoney, 2);
				var actualSum = CurrentCount > 0
					? Math.Round(sum - BonusesWrittenOff, 2)
					: sum;

				return Math.Max(0, actualSum);
			}
		}

		public virtual decimal OriginalSum => Math.Round(Price * Count - (OriginalDiscountMoney ?? 0), 2);

		public virtual bool RentVisible => OrderItemRentSubType == OrderItemRentSubType.RentServiceItem;
		
		public virtual void CalculateVATType()
		{
			if(!NHibernateUtil.IsInitialized(Nomenclature))
			{
				NHibernateUtil.Initialize(Nomenclature);
			}

			if(!NHibernateUtil.IsInitialized(Order))
			{
				NHibernateUtil.Initialize(Order);
			}

			if(Order == null || Nomenclature == null)
			{
				return;
			}

			var organization = Order.Contract?.Organization;

			var vatRateVersion = Nomenclature.GetEffectiveVatRateVersion(organization, Order.DeliveryDate);
			
			if(vatRateVersion == null)
			{
				throw new InvalidOperationException($"У товара #{Nomenclature.Id} отсутствует версия НДС на дату доставки заказа #{Order.DeliveryDate}");
			}
			
			ValueAddedTax = CanUseVAT() ? vatRateVersion.VatRate.VatNumericValue : 0;
			
			RecalculateVAT();
		}
		
		private bool CanUseVAT()
		{
			if(!NHibernateUtil.IsInitialized(Order))
			{
				NHibernateUtil.Initialize(Order);
			}

			bool canUseVAT = true;

			if(Order.Contract?.Organization != null)
			{
				canUseVAT = Nomenclature.GetEffectiveVatRateVersion(Order.Contract.Organization, Order.DeliveryDate)?.VatRate.VatNumericValue != 0;
			}

			return canUseVAT;
		}
		
		protected virtual void RecalculateVAT()
		{
			if(Order == null)
			{
				return;
			}

			if(!CanUseVAT())
			{
				IncludeNDS = null;
				return;
			}

			if(CanUseVAT() && ValueAddedTax.HasValue)
			{
				IncludeNDS = Math.Round(ActualSum * ValueAddedTax.Value / (1 + ValueAddedTax.Value), 2);
			}
		}

		/// <summary>
		/// Устанавливает значения скидки строки заказа без вызова событий изменения свойств. 
		/// События вызываются только после установки всех значений
		/// </summary>
		/// <param name="discountValue">Данные скидки <see cref="IDiscountValue"/></param>
		protected void SetDiscountValuesBatch(IDiscountValue discountValue)
		{
			var isDiscountMoneyChanged = _discountMoney != discountValue.DiscountMoney;
			var isDiscountPercentChanged = _discount != discountValue.Discount;
			var isDiscountInMoneyChanged = _isDiscountInMoney != discountValue.IsDiscountMoney;

			_discountMoney = discountValue.DiscountMoney;
			_discount = discountValue.Discount;
			_isDiscountInMoney = discountValue.IsDiscountMoney;

			if(isDiscountMoneyChanged)
			{
				OnPropertyChanged(nameof(DiscountMoney));
			}

			if(isDiscountPercentChanged)
			{
				OnPropertyChanged(nameof(Discount));
			}

			if(isDiscountInMoneyChanged)
			{
				OnPropertyChanged(nameof(IsDiscountInMoney));
			}
		}
	}
}
