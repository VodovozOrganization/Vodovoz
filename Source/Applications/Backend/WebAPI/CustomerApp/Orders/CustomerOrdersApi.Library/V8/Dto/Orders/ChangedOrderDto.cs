namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Номер измененного онлайн заказа, если есть и заказа
	/// </summary>
	public class ChangedOrderDto
	{
		/// <summary>
		/// Номер онлайн заказа
		/// </summary>
		public int? OnlineOrderId { get; set; }

		/// <summary>
		/// Создаёт результат с идентификатором изменённого онлайн-заказа
		/// </summary>
		/// <param name="onlineOrderId">Идентификатор онлайн-заказа</param>
		public static ChangedOrderDto Create(int? onlineOrderId) =>
			new()
			{
				OnlineOrderId = onlineOrderId
			};
	}
}
