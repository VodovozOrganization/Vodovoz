using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using QS.Extensions.Observable.Collections.List;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Interfaces.Sale;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Goods;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Domain.Orders.OrdersWithoutShipment
{
	public class OrderWithoutShipmentForAdvancePaymentItem
		: OrderWithoutShipmentForAdvancePaymentItemEntity,
			IApplyDiscountReasonItem,
			IRecalculateTax,
			ISaleItem
	{
		private PersonalDiscount _personalDiscount;
		private IObservableList<DiscountReasonBase> _discountReasons = new ObservableList<DiscountReasonBase>();
		private bool _isFixedPrice;

		OrderWithoutShipmentForAdvancePayment orderWithoutDeliveryForAdvancePayment;
		[Display(Name = "Счет без отгрузки на предоплату")]
		public virtual new OrderWithoutShipmentForAdvancePayment OrderWithoutDeliveryForAdvancePayment {
			get => orderWithoutDeliveryForAdvancePayment;
			set => SetField(ref orderWithoutDeliveryForAdvancePayment, value);
		}

		Nomenclature nomenclature;

		[Display(Name = "Номенклатура")]
		public virtual new Nomenclature Nomenclature {
			get => nomenclature;
			protected set => SetField(ref nomenclature, value);
		}

		[Display(Name = "Основания скидок на товар")]
		public virtual IObservableList<DiscountReasonBase> DiscountReasons {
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

		#region IApplyDiscountReasonItem implementation

		/// <inheritdoc/>
		public decimal ActualSum => Sum;
		/// <inheritdoc/>
		public virtual bool IsFixedPrice => _isFixedPrice;
		
		/// <inheritdoc/>
		public virtual PromotionalSet PromoSet => null;
		/// <inheritdoc/>
		IList<DiscountReasonBase> IApplyDiscountReasonItem.DiscountReasons => DiscountReasons;
		/// <inheritdoc/>
		public IDiscountValue DiscountData => DiscountValue.Create(IsDiscountInMoney, Discount, DiscountMoney);
		/// <inheritdoc/>
		public void SetDiscount(IDiscountValue discountValue)
		{
			IsDiscountInMoney = discountValue.IsDiscountMoney;
			DiscountMoney = discountValue.DiscountMoney;
			Discount = discountValue.Discount;
		}

		#endregion

		#region IRecalculateTax implementation

		public IRecalculateTaxSource RecalculateTaxSource => OrderWithoutDeliveryForAdvancePayment;
		IDepositNomenclature IRecalculateTax.Nomenclature => Nomenclature;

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

		bool ISaleItem.IsFixedPrice
		{
			get => _isFixedPrice;
			set => _isFixedPrice = value;
		}

		PromotionalSet IGetFixedPrice.PromoSet => null;
		IEnumerable<DiscountReasonBase> IDiscountReasons.DiscountReasons => DiscountReasons;
		
		#endregion
		
		#region IPrice implementation
		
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

		int RentEquipmentCount {
			get {
				return 0;
			}
		}

		int RentTime {
			get {
				return 0;
			}
		}

		public virtual decimal ManualChangingDiscount
		{
			get => IsDiscountInMoney ? DiscountMoney : Discount;
			set
			{
				if(IsDiscountInMoney)
				{
					DiscountMoney = value;
				}
				else
				{
					Discount = value;
				}
			}
		}

		public virtual bool IsRentCategory => RentEquipmentCount > 0;

		public virtual string RentString {
			get {
				int rentCount = RentTime;
				int count = RentEquipmentCount;

				if(rentCount != 0)
					return string.Format($"{count}*{rentCount}");
				return string.Empty;
			}
		}

		public virtual bool CanEditPrice {
			get {
				return Nomenclature.GetCategoriesWithEditablePrice().Contains(Nomenclature.Category);
			}
		}

		public virtual string NomenclatureString => Nomenclature != null ? Nomenclature.Name : string.Empty;

		/// <summary>
		/// Текущее количество товара
		/// </summary>
		public virtual decimal CurrentCount => Count;

		public virtual decimal CurrentRawPrice => Price * CurrentCount;

		/// <summary>
		/// Наименования оснований скидки через запятую
		/// </summary>
		public virtual string DiscountReasonsNames =>
			string.Join(", ", DiscountReasons.Select(x => x.Name));
		
		internal static OrderWithoutShipmentForAdvancePaymentItem Create(
			OrderWithoutShipmentForAdvancePayment orderWithoutShipment,
			decimal count,
			Nomenclature nomenclature
		)
		{
			return new OrderWithoutShipmentForAdvancePaymentItem {
				OrderWithoutDeliveryForAdvancePayment = orderWithoutShipment,
				Count = count,
				Nomenclature = nomenclature
			};
		}
	}
}
