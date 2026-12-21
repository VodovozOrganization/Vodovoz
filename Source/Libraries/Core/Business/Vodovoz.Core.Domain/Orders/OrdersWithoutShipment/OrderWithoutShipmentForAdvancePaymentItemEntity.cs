using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Goods;

namespace Vodovoz.Core.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Строка счета без отгрузки на предоплату
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "строки счета без отгрузки на предоплату",
		Nominative = "строка счета без отгрузки на предоплату")]
	public class OrderWithoutShipmentForAdvancePaymentItemEntity : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private OrderWithoutShipmentForAdvancePaymentEntity _orderWithoutDeliveryForAdvancePayment;
		private NomenclatureEntity _nomenclature;
		private bool _isUserPrice;
		private decimal _price;
		private decimal _count = -1;
		private decimal? _includeNDS;
		private bool _isDiscountInMoney;
		private decimal _discount;
		private decimal? _valueAddedTax;
		private decimal _discountMoney;
		private decimal _discountByStock;
		private bool _isAlternativePrice;

		/// <summary>
		/// Id строки
		/// </summary>
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		/// <summary>
		/// Счет без отгрузки на предоплату
		/// </summary>
		[Display(Name = "Счет без отгрузки на предоплату")]
		public virtual OrderWithoutShipmentForAdvancePaymentEntity OrderWithoutDeliveryForAdvancePayment
		{
			get => _orderWithoutDeliveryForAdvancePayment;
			set => SetField(ref _orderWithoutDeliveryForAdvancePayment, value);
		}

		/// <summary>
		/// Номенклатура
		/// </summary>
		[Display(Name = "Номенклатура")]
		public virtual NomenclatureEntity Nomenclature
		{
			get => _nomenclature;
			protected set => SetField(ref _nomenclature, value);
		}

		/// <summary>
		/// Цена установлена пользователем
		/// </summary>
		[Display(Name = "Цена установлена пользователем")]
		public virtual bool IsUserPrice
		{
			get => _isUserPrice;
			set => SetField(ref _isUserPrice, value);
		}

		/// <summary>
		/// Цена
		/// </summary>
		[Display(Name = "Цена")]
		public virtual decimal Price
		{
			get => _price;
			protected set => SetField(ref _price, value);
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
		/// Сумма НДС
		/// </summary>
		[Display(Name = "Включая НДС")]
		public virtual decimal? IncludeNDS
		{
			get => _includeNDS;
			set => SetField(ref _includeNDS, value);
		}

		/// <summary>
		/// Скидка в деньгах
		/// </summary>
		[Display(Name = "Скидка деньгами?")]
		public virtual bool IsDiscountInMoney
		{
			get => _isDiscountInMoney;
			protected set => SetField(ref _isDiscountInMoney, value);
		}

		/// <summary>
		/// Процент скидки на товар
		/// </summary>
		[Display(Name = "Процент скидки на товар")]
		public virtual decimal Discount
		{
			get => _discount;
			protected set => SetField(ref _discount, value);
		}

		/// <summary>
		/// Ставка НДС на момент создания
		/// </summary>
		[Display(Name = "НДС на момент создания заказа")]
		public virtual decimal? ValueAddedTax
		{
			get => _valueAddedTax;
			set => SetField(ref _valueAddedTax, value);
		}

		/// <summary>
		/// Скидка на товар в деньгах
		/// </summary>
		[Display(Name = "Скидка на товар в деньгах")]
		public virtual decimal DiscountMoney
		{
			get => _discountMoney;
			protected set => SetField(ref _discountMoney, value);
		}

		/// <summary>
		/// Скидка по акции
		/// </summary>
		[Display(Name = "Скидка по акции")]
		public virtual decimal DiscountByStock
		{
			get => _discountByStock;
			set => SetField(ref _discountByStock, value);
		}

		/// <summary>
		/// Альтернативная цена
		/// </summary>
		[Display(Name = "Альтернативная цена?")]
		public virtual bool IsAlternativePrice
		{
			get => _isAlternativePrice;
			set => SetField(ref _isAlternativePrice, value);
		}

		/// <summary>
		/// Сумма строки с учетом скидки
		/// </summary>
		public virtual decimal Sum => Price * Count - DiscountMoney;
	}
}
