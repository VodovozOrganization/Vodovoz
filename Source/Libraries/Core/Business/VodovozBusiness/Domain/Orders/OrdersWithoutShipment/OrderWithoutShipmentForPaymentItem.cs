using System.ComponentModel.DataAnnotations;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Vodovoz.Domain.Orders.OrdersWithoutShipment
{
	public class OrderWithoutShipmentForPaymentItem : OrderWithoutShipmentForPaymentItemEntity
	{
		OrderWithoutShipmentForPayment orderWithoutDeliveryForPayment;
		[Display(Name = "Счет без отгрузки на постоплату")]
		public virtual new OrderWithoutShipmentForPayment OrderWithoutDeliveryForPayment {
			get => orderWithoutDeliveryForPayment;
			set => SetField(ref orderWithoutDeliveryForPayment, value);
		}

		Order order;
		[Display(Name = "Заказ")]
		public virtual new Order Order {
			get => order;
			set => SetField(ref order, value);
		}

		public OrderWithoutShipmentForPaymentItem() { }
	}
}
