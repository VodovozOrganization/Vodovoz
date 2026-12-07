using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Core.Infrastructure;
using QS.DomainModel.Entity;
using QS.Extensions.Observable.Collections.List;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Domain.Orders;

namespace VodovozBusiness.Domain.Sale
{
	public abstract class OnlineOrderTemplateItemBase : PropertyChangedBase
	{
		private bool _isDiscountInMoney;
		private decimal _percentDiscount;
		private decimal _moneyDiscount;
		private bool _calculatedIsDiscountInMoney;
		private decimal _calculatedPercentDiscount;
		private decimal _calculatedMoneyDiscount;
		private IObservableList<DiscountReasonBase> _discountReasons = new ObservableList<DiscountReasonBase>();
		private decimal _calculatedPrice;
		private bool _isUserPrice;
		private bool _isFixedPrice;

		/// <summary>
		/// Статус
		/// </summary>
		public virtual OnlineOrderTemplateItemStatus Status { get; set; }

		/// <summary>
		/// Рассчитанная цена
		/// </summary>
		[Display(Name = "Рассчитанная цена")]
		public virtual decimal CalculatedPrice
		{
			get => _calculatedPrice;
			set => SetField(ref _calculatedPrice, value);
		}

		/// <summary>
		/// Сумма по рассчитанным параметрам
		/// </summary>
		public abstract decimal CalculatedSum { get; }
		
		/// <summary>
		/// Можно менять цену
		/// </summary>
		public abstract bool CanEditPrice { get; set; }
		
		/// <summary>
		/// Скидка в деньгах
		/// </summary>
		[Display(Name = "Скидка в деньгах")]
		public virtual bool IsDiscountInMoney
		{
			get => _isDiscountInMoney;
			set => SetField(ref _isDiscountInMoney, value);
		}

		/// <summary>
		/// Скидка в процентах
		/// </summary>
		[Display(Name = "Скидка в процентах")]
		public virtual decimal PercentDiscount
		{
			get => _percentDiscount;
			set => SetField(ref _percentDiscount, value);
		}
		
		/// <summary>
		/// Скидка в деньгах
		/// </summary>
		[Display(Name = "Скидка в деньгах")]
		public virtual decimal MoneyDiscount
		{
			get => _moneyDiscount;
			set => SetField(ref _moneyDiscount, value);
		}
		
		/// <summary>
		/// Рассчитанный тип скидки
		/// </summary>
		[Display(Name = "Рассчитанный тип скидки")]
		public virtual bool CalculatedIsDiscountInMoney
		{
			get => _calculatedIsDiscountInMoney;
			set => SetField(ref _calculatedIsDiscountInMoney, value);
		}

		/// <summary>
		/// Рассчитанная скидка в процентах
		/// </summary>
		[Display(Name = "Рассчитанная скидка в процентах")]
		public virtual decimal CalculatedPercentDiscount
		{
			get => _calculatedPercentDiscount;
			set => SetField(ref _calculatedPercentDiscount, value);
		}
		
		/// <summary>
		/// Рассчитанная скидка в деньгах
		/// </summary>
		[Display(Name = "Рассчитанная скидка в деньгах")]
		public virtual decimal CalculatedMoneyDiscount
		{
			get => _calculatedMoneyDiscount;
			set => SetField(ref _calculatedMoneyDiscount, value);
		}
		
		/// <summary>
		/// Список оснований скидок
		/// </summary>
		[Display(Name = "Список оснований скидок")]
		public virtual IObservableList<DiscountReasonBase> DiscountReasons
		{
			get => _discountReasons;
			set => SetField(ref _discountReasons, value);
		}
		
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
		
		public abstract decimal Sum { get; }
		
		/// <summary>
		/// Получение сохраненного значения скидки
		/// </summary>
		public virtual decimal GetSavedDiscount =>
			IsDiscountInMoney
				? MoneyDiscount
				: PercentDiscount;

		/// <summary>
		/// Рассчитанная скидка
		/// </summary>
		public virtual IDiscountValue CalculatedDiscountValue { get; set; } = new DiscountValue();

		public virtual bool IsMasterNomenclature => false;
		
		/// <summary>
		/// Получение сохраненного значения скидки
		/// </summary>
		public virtual decimal GetCalculatedDiscount =>
			CalculatedIsDiscountInMoney
				? CalculatedMoneyDiscount
				: CalculatedPercentDiscount;
		
		/// <summary>
		/// Наименования оснований скидки через запятую
		/// </summary>
		public virtual string DiscountReasonsNames =>
			string.Join(", ", DiscountReasons.Select(x => x.Name));
		
		public virtual string StatusText => Status.GetEnumDisplayName();
	}
	
	/// <summary>
	/// Статус расхождений позиции шаблона автозаказа
	/// </summary>
	[Flags]
	public enum OnlineOrderTemplateItemStatus
	{
		/// <summary>
		/// Нет расхождений
		/// </summary>
		[Display(Name = "Нет расхождений")]
		Ok = 0,

		/// <summary>
		/// Цена изменилась
		/// </summary>
		[Display(Name = "Цена изменилась")]
		PriceChanged = 1,

		/// <summary>
		/// Скидка изменилась
		/// </summary>
		[Display(Name = "Скидка изменилась")]
		DiscountChanged = 2,

		/// <summary>
		/// Основание скидки заархивировано
		/// </summary>
		[Display(Name = "Основание скидки заархивировано")]
		DiscountReasonArchived = 4,

		/// <summary>
		/// Позиция недоступна для продажи
		/// </summary>
		[Display(Name = "Позиция недоступна для продажи")]
		PositionUnavailable = 8
	}
}
