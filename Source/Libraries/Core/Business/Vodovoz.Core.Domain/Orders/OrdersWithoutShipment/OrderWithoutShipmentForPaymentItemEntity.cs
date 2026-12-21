using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Orders.OrdersWithoutShipment
{
	/// <summary>
	/// Строка счета без отгрузки на постоплату
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "строки счета без отгрузки на постоплату",
		Nominative = "строка счета без отгрузки на постоплату")]
	public class OrderWithoutShipmentForPaymentItemEntity : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private OrderWithoutShipmentForPaymentEntity _orderWithoutDeliveryForPayment;
		private OrderEntity _order;

		/// <summary>
		/// Id строки
		/// </summary>
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		/// <summary>
		/// Счет без отгрузки на постоплату
		/// </summary>
		[Display(Name = "Счет без отгрузки на постоплату")]
		public virtual OrderWithoutShipmentForPaymentEntity OrderWithoutDeliveryForPayment
		{
			get => _orderWithoutDeliveryForPayment;
			set => SetField(ref _orderWithoutDeliveryForPayment, value);
		}

		/// <summary>
		/// Заказ
		/// </summary>
		[Display(Name = "Заказ")]
		public virtual OrderEntity Order
		{
			get => _order;
			set => SetField(ref _order, value);
		}
	}
}
