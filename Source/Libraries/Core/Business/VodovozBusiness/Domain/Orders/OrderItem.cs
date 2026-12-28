using Autofac;
using NHibernate;
using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using QS.HistoryLog;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Operations;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.Domain.WageCalculation.CalculationServices.RouteList;
using Vodovoz.Extensions;
using Vodovoz.Settings.Nomenclature;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Domain.Orders
{
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "строки заказа",
		Nominative = "строка заказа")]
	[HistoryTrace]
	public class OrderItem :
		OrderItemEntity,
		IOrderItemWageCalculationSource,
		IProduct,
		IOrderSaleItem,
		IOrderItemWithBonuses,
		IRecalculateRentCount,
		IPreserveDiscount
	{
		private Order _order;
		private Equipment _equipment;
		private CounterpartyMovementOperation _counterpartyMovementOperation;
		private PaidRentPackage _paidRentPackage;
		private FreeRentPackage _freeRentPackage;
		private OrderItem _copiedFromUndelivery;
		private Nomenclature _nomenclature;
		private PromotionalSet _promoSet;
		private PersonalDiscount _personalDiscount;
		private int _bonusesWrittenOff;
		private string _mindboxLineId;
		private IObservableList<DiscountReasonBase> _discountReasons = new ObservableList<DiscountReasonBase>();
		private IObservableList<DiscountReasonBase> _originalDiscountReasons = new ObservableList<DiscountReasonBase>();
		private IList<OnlineOrderItemOrderItem> _mindboxAllocations = new List<OnlineOrderItemOrderItem>();
		private INomenclatureSettings _nomenclatureSettings => ScopeProvider.Scope.Resolve<INomenclatureSettings>();

		protected OrderItem()
		{
		}

		#region Свойства

		[Display(Name = "Заказ")]
		public virtual new Order Order
		{
			get => _order;
			protected set => SetField(ref _order, value);
		}

		[Display(Name = "Оборудование")]
		public virtual Equipment Equipment
		{
			get => _equipment;
			set => SetField(ref _equipment, value);
		}

		public virtual CounterpartyMovementOperation CounterpartyMovementOperation
		{
			get => _counterpartyMovementOperation;
			set => SetField(ref _counterpartyMovementOperation, value);
		}

		#region Аренда

		[Display(Name = "Пакет платной аренды")]
		public virtual PaidRentPackage PaidRentPackage
		{
			get => _paidRentPackage;
			set => SetField(ref _paidRentPackage, value);
		}


		[Display(Name = "Пакет бесплатной аренды")]
		public virtual FreeRentPackage FreeRentPackage
		{
			get => _freeRentPackage;
			set => SetField(ref _freeRentPackage, value);
		}

		#endregion Аренда

		public virtual new OrderItem CopiedFromUndelivery
		{
			get => _copiedFromUndelivery;
			set => SetField(ref _copiedFromUndelivery, value);
		}

		[Display(Name = "Номенклатура")]
		public virtual new Nomenclature Nomenclature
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

		/// <summary>
		/// Идентификатор строки заказа в Mindbox
		/// </summary>
		[Display(Name = "ID строки в Mindbox")]
		public virtual string MindboxLineId
		{
			get => _mindboxLineId;
			set => SetField(ref _mindboxLineId, value);
		}

		/// <summary>
		/// Распределения строки по строкам online-заказа
		/// </summary>
		[Display(Name = "Распределение по online-заказу")]
		public virtual IList<OnlineOrderItemOrderItem> MindboxAllocations
		{
			get => _mindboxAllocations;
			set => SetField(ref _mindboxAllocations, value);
		}

		[Display(Name = "Основания скидки на товар")]
		public virtual IObservableList<DiscountReasonBase> DiscountReasons
		{
			get => _discountReasons;
			set => SetField(ref _discountReasons, value);
		}
		
		IEnumerable<DiscountReasonBase> IDiscountReasons.DiscountReasons => DiscountReasons;

		[Display(Name = "Основания скидки на товар до отмены заказа")]
		public virtual IObservableList<DiscountReasonBase> OriginalDiscountReasons
		{
			get => _originalDiscountReasons;
			set => SetField(ref _originalDiscountReasons, value);
		}

		#endregion

		#region IApplyDiscountReason implementation

		public virtual IDiscountValue DiscountData => DiscountValue.Create(IsDiscountInMoney, Discount, DiscountMoney);

		IList<DiscountReasonBase> IApplyDiscountReasonItem.DiscountReasons => DiscountReasons;
		
		public virtual void SetDiscount(IDiscountValue discountValue)
		{
			SetDiscountValuesBatch(discountValue);
		}

		#endregion

		#region Вычисляемые

		public virtual bool CanShowReturnedCount =>
			Order.OrderStatus >= OrderStatus.OnTheWay && ReturnedCount > 0
			&& Nomenclature.GetCategoriesForShipment().Contains(Nomenclature.Category);

		public virtual decimal GetDiscount => IsDiscountInMoney ? DiscountMoney : Discount;

		/// <summary>
		/// Сумма позиции с учетом списанных бонусов
		/// </summary>
		public override decimal ActualSum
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

		public virtual decimal CurrentRawPrice => Price * CurrentCount;

		public virtual void SetNomenclature(Nomenclature nomenclature)
		{
			Nomenclature = nomenclature;
			CalculateVATType();
		}

		private decimal GetPercentDiscount() => IsDiscountInMoney ? (100 * DiscountMoney) / (Price * CurrentCount) : Discount;

		public virtual void SetDiscountByStock(DiscountReasonBase discountReasonForStockBottle, decimal discountPercent)
		{
			discountPercent = discountPercent > 100 ? 100 : discountPercent < 0 ? 0 : discountPercent;

			var existingPercent = GetPercentDiscount();
			if(existingPercent == 100 && DiscountByStock == 0)
			{
				return;
			}

			decimal originalExistingPercent = 100 * (existingPercent - DiscountByStock) / (100 - DiscountByStock);

			decimal resultDiscount = originalExistingPercent + (100 - originalExistingPercent) / 100 * discountPercent;

			Discount = resultDiscount;
			DiscountMoney = Price * CurrentCount * Discount / 100;
			DiscountByStock = discountPercent;

			if(Discount == 0)
			{
				DiscountReasons.Clear();
			}
			else if((!DiscountReasons.Any() && PromoSet == null) || (!DiscountReasons.Any() && PromoSet != null && existingPercent == 0))
			{
				DiscountReasons.Add(discountReasonForStockBottle);
			}

			RecalculateVAT();
		}

		public virtual bool CanEditPrice
		{
			get
			{
				if(PromoSet != null)
				{
					return false;
				}

				if(RentType != OrderRentType.None)
				{
					return false;
				}

				if(Nomenclature.Id == _nomenclatureSettings.MasterCallNomenclatureId)
				{
					return false;
				}

				return NomenclatureEntity.GetCategoriesWithEditablePrice().Contains(Nomenclature.Category);
			}
		}

		public virtual string NomenclatureString => Nomenclature != null ? Nomenclature.Name : string.Empty;

		public virtual string Title => $"[{Order.Title}] {Nomenclature.Name} - {Count}*{Price}={Sum}";

		public virtual decimal TotalCountInOrder =>
			Nomenclature.IsWater19L
			? Order.GetTotalWater19LCount(true, true)
			: Count;

		public virtual bool IsTrueMarkCodesMustBeAdded =>
			Nomenclature?.IsAccountableInTrueMark == true
			&& Count > 0;

		#region IOrderItemWageCalculationSource implementation

		public virtual decimal InitialCount => Count;

		public virtual decimal PercentForMaster => (decimal)Nomenclature.PercentForMaster;

		public virtual bool IsMasterNomenclature => Nomenclature.Category == NomenclatureCategory.master;

		#endregion IOrderItemWageCalculationSource implementation

		#endregion

		#region Методы

		public virtual CounterpartyMovementOperation UpdateCounterpartyOperation(IUnitOfWork uow)
		{
			if(!ActualCount.HasValue || ActualCount.Value == 0)
			{
				if(CounterpartyMovementOperation != null && CounterpartyMovementOperation.Id > 0)
				{
					uow.Delete(CounterpartyMovementOperation);
				}

				CounterpartyMovementOperation = null;
				return null;
			}

			if(Nomenclature == null)
			{
				throw new InvalidOperationException("Номенклатура не может быть null");
			}

			if(CounterpartyMovementOperation == null)
			{
				CounterpartyMovementOperation = new CounterpartyMovementOperation
				{
					Nomenclature = Nomenclature,
					OperationTime = Order.DeliveryDate.Value.Date.AddHours(23).AddMinutes(59),
					Amount = ActualCount.Value,//не могу представить ситуацию с null - пусть будет exception если что
					Equipment = Equipment,
					IncomingCounterparty = Order.Client,
					IncomingDeliveryPoint = Order.DeliveryPoint,
				};
			}
			else
			{
				CounterpartyMovementOperation.Amount = ActualCount.Value;
				CounterpartyMovementOperation.IncomingCounterparty = Order.Client;
				CounterpartyMovementOperation.IncomingDeliveryPoint = Order.DeliveryPoint;
			}

			return CounterpartyMovementOperation;
		}
		
		public virtual bool HasZeroCountOrSum() => Count <= 0 || Sum == default;

		public virtual bool IsTrueMarkCodesMustBeAddedInWarehouse(ICounterpartyEdoAccountController edoAccountController)
		{
			return IsTrueMarkCodesMustBeAdded
				&& (Order.IsNeedIndividualSetOnLoad(edoAccountController) || Order.IsNeedIndividualSetOnLoadForTender);
		}

		#endregion

		#region Внутрение

		public override void CalculateVATType()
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
				throw new InvalidOperationException($"У товара #{Nomenclature.Id} отсутствует версия НДС на дату доставки #{Order.DeliveryDate}");
			}
			
			ValueAddedTax =  CanUseVAT() ? vatRateVersion.VatRate.VatNumericValue : 0;
			
			RecalculateVAT();
		}

		private void RecalculateVAT()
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

		#endregion

		/// <summary>
		/// Устанавливает тип скидки (проценты или деньги).
		/// </summary>
		/// <param name="isDiscountInMoney">true - скидка в деньгах, false - в процентах</param>
		public virtual void SetIsDiscountInMoney(bool isDiscountInMoney)
		{
			IsDiscountInMoney = isDiscountInMoney;
		}

		internal static OrderItem CreateNewDailyRentServiceItem(IOrderSaleHandler saleHandler, Order order, PaidRentPackage paidRentPackage)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = 1,
				RentCount = 1,
				RentType = OrderRentType.DailyRent,
				OrderItemRentSubType = OrderItemRentSubType.RentServiceItem,
				PaidRentPackage = paidRentPackage,
				Nomenclature = paidRentPackage.RentServiceDaily
			};

			newItem.UpdatePriceWithRecalculate((SaleItemPriceType.General, paidRentPackage.PriceDaily), saleHandler);

			return newItem;
		}

		internal static OrderItem CreateNewDailyRentDepositItem(IOrderSaleHandler saleHandler, Order order, PaidRentPackage paidRentPackage)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = 1,
				RentType = OrderRentType.DailyRent,
				OrderItemRentSubType = OrderItemRentSubType.RentDepositItem,
				PaidRentPackage = paidRentPackage,
				Nomenclature = paidRentPackage.DepositService
			};

			newItem.UpdatePriceWithRecalculate((SaleItemPriceType.General, paidRentPackage.Deposit), saleHandler);

			return newItem;
		}

		internal static OrderItem CreateNewNonFreeRentServiceItem(IOrderSaleHandler saleHandler, Order order, PaidRentPackage paidRentPackage)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = 1,
				RentCount = 1,
				RentType = OrderRentType.NonFreeRent,
				OrderItemRentSubType = OrderItemRentSubType.RentServiceItem,
				PaidRentPackage = paidRentPackage,
				Nomenclature = paidRentPackage.RentServiceMonthly
			};

			newItem.UpdatePriceWithRecalculate((SaleItemPriceType.General, paidRentPackage.PriceMonthly), saleHandler);

			return newItem;
		}

		internal static OrderItem CreateNewNonFreeRentDepositItem(IOrderSaleHandler saleHandler, Order order, PaidRentPackage paidRentPackage)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = 1,
				RentType = OrderRentType.NonFreeRent,
				OrderItemRentSubType = OrderItemRentSubType.RentDepositItem,
				PaidRentPackage = paidRentPackage,
				Nomenclature = paidRentPackage.DepositService
			};

			newItem.UpdatePriceWithRecalculate((SaleItemPriceType.General, paidRentPackage.Deposit), saleHandler);

			return newItem;
		}

		internal static OrderItem CreateNewFreeRentDepositItem(IOrderSaleHandler saleHandler, Order order, FreeRentPackage freeRentPackage)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = 1,
				RentType = OrderRentType.FreeRent,
				OrderItemRentSubType = OrderItemRentSubType.RentDepositItem,
				FreeRentPackage = freeRentPackage,
				Nomenclature = freeRentPackage.DepositService
			};

			newItem.UpdatePriceWithRecalculate((SaleItemPriceType.General, freeRentPackage.Deposit), saleHandler);

			return newItem;
		}

		internal static OrderItem CreateForSale(
			IOrderSaleHandler saleHandler,
			Order order,
			NewOrderSaleItem newOrderSaleItem)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = newOrderSaleItem.Count,
				Equipment = newOrderSaleItem.Equipment,
				Nomenclature = newOrderSaleItem.Nomenclature,
				GiftItem = newOrderSaleItem.GiftItem
			};

			newItem.UpdatePriceWithRecalculate(newOrderSaleItem.PriceData, saleHandler);

			return newItem;
		}

		internal static OrderItem CreateForSaleWithDiscount(
			IOrderSaleHandler saleHandler,
			Order order,
			NewOrderSaleItem newOrderSaleItem
			)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = newOrderSaleItem.Count,
				Equipment = null,
				Nomenclature = newOrderSaleItem.Nomenclature,
				IsDiscountInMoney = newOrderSaleItem.IsDiscountInMoney,
				Discount = newOrderSaleItem.Discount,
				DiscountMoney = newOrderSaleItem.Discount,
				PromoSet = newOrderSaleItem.PromoSet,
				GiftItem = newOrderSaleItem.GiftItem
			};
			
			if(newOrderSaleItem.DiscountReasons != null && newOrderSaleItem.DiscountReasons.Any())
			{
				foreach(var reason in newOrderSaleItem.DiscountReasons)
				{
					if(reason is null)
					{
						continue;
					}

					if(newItem.DiscountReasons.Any(x => x.Id == reason.Id))
					{
						continue;
					}

					newItem.DiscountReasons.Add(reason);
				}
			}

			newItem.UpdatePriceWithRecalculate(newOrderSaleItem.PriceData, saleHandler);

			return newItem;
		}

		internal static OrderItem CreateDeliveryOrderItem(
			IOrderSaleHandler saleHandler,
			Order order,
			Nomenclature nomenclature,
			decimal price)
		{
			var newItem = new OrderItem
			{
				Order = order,
				Count = 1,
				Nomenclature = nomenclature
			};

			newItem.UpdatePriceWithRecalculate((SaleItemPriceType.User, price), saleHandler);

			return newItem;
		}

		public static OrderItem CreateEmptyWithId(int id)
		{
			return new OrderItem { Id = id };
		}

		/// <summary>
		/// Наименования оснований скидки через запятую
		/// </summary>
		public virtual string DiscountReasonsNames =>
			string.Join(", ", DiscountReasons.Select(x => x.Name));

		/// <summary>
		/// Наименования исходных оснований скидки до отмены заказа через запятую
		/// </summary>
		public virtual string OriginalDiscountReasonsNames =>
			string.Join(", ", OriginalDiscountReasons.Select(x => x.Name));

		#region implementations

		#region ICount implementaiton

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
		
		#region IRecalculateRentCount implementaiton
		
		int IRecalculateRentCount.RentCount
		{
			get => RentCount;
			set
			{
				if(RentCount == value)
				{
					return;
				}
				
				RentCount = value;
				OnPropertyChanged();
			}
		}

		#endregion

		#region IPreserveDiscount implementation

		IList<DiscountReasonBase> IPreserveDiscount.OriginalDiscountReasons => OriginalDiscountReasons;

		#endregion

		#region IOrderSaleItem implementation

		decimal? IOrderSaleItem.ActualCount
		{
			get => ActualCount;
			set
			{
				if(ActualCount == value)
				{
					return;
				}
				
				ActualCount = value;
				OnPropertyChanged();
			}
		}

		bool IOrderSaleItem.CopiedFromUndelivery => CopiedFromUndelivery != null;

		#endregion

		#endregion
	}
}
