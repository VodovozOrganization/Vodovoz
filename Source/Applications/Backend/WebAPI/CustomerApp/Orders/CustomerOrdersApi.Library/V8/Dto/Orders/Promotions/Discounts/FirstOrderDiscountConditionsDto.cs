namespace CustomerOrdersApi.Library.V8.Dto.Orders.Promotions.Discounts
{
	/// <summary>
	/// Результат проверки доступности скидки на первый заказ для клиента
	/// </summary>
	public class FirstOrderDiscountConditionsDto
	{
		/// <summary>
		/// Указывает доступна ли скидка на первый заказ для клиента
		/// </summary>
		public bool DiscountIsAvailable { get; set; }

		/// <summary>
		/// Создаёт результат проверки доступности скидки на первый заказ
		/// </summary>
		/// <param name="isDiscountAvailable">Доступна ли скидка на первый заказ</param>
		public static FirstOrderDiscountConditionsDto Create(bool isDiscountAvailable) =>
			new FirstOrderDiscountConditionsDto
			{
				DiscountIsAvailable = isDiscountAvailable
			};
	}
}
