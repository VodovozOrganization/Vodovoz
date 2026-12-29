using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Domain.Orders
{
	/// <summary>
	/// Соответствие строки онлайн-заказа строке заказа ERP
	/// </summary>
	[Appellative(
		Nominative = "Соответствие строки онлайн-заказа строке заказа ERP",
		NominativePlural = "Соответствия строк онлайн-заказа строкам заказа ERP")]
	public class OnlineOrderItemOrderItem : PropertyChangedBase, IDomainObject
	{
		private OnlineOrderItem _onlineOrderItem;
		private OrderItem _orderItem;
		private string _mindboxLineId;
		private decimal _quantity;
		private int _bonusesWrittenOff;

		public virtual int Id { get; set; }

		/// <summary>
		/// Строка онлайн-заказа
		/// </summary>
		[Display(Name = "Строка онлайн-заказа")]
		public virtual OnlineOrderItem OnlineOrderItem
		{
			get => _onlineOrderItem;
			set => SetField(ref _onlineOrderItem, value);
		}

		/// <summary>
		/// Строка заказа ERP
		/// </summary>
		[Display(Name = "Строка заказа ERP")]
		public virtual OrderItem OrderItem
		{
			get => _orderItem;
			set => SetField(ref _orderItem, value);
		}

		/// <summary>
		/// Идентификатор строки в Mindbox
		/// </summary>
		[Display(Name = "ID строки в Mindbox")]
		public virtual string MindboxLineId
		{
			get => _mindboxLineId;
			set => SetField(ref _mindboxLineId, value);
		}

		/// <summary>
		/// Количество товара в части
		/// </summary>
		[Display(Name = "Количество")]
		public virtual decimal Quantity
		{
			get => _quantity;
			set => SetField(ref _quantity, value);
		}

		/// <summary>
		/// Списано бонусов на часть
		/// </summary>
		[Display(Name = "Списано бонусов")]
		public virtual int BonusesWrittenOff
		{
			get => _bonusesWrittenOff;
			set => SetField(ref _bonusesWrittenOff, value);
		}
	}
}
