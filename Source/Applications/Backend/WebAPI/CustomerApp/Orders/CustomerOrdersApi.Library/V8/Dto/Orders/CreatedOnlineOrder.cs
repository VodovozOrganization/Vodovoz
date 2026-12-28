namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Информация по созданному онлайн заказу
	/// </summary>
	public class CreatedOnlineOrder
	{
		/// <summary>
		/// Создаёт пустой экземпляр информации о созданном онлайн-заказе
		/// </summary>
		public CreatedOnlineOrder() { }
		private CreatedOnlineOrder(int onlineOrderId)
		{
			OnlineOrderId = onlineOrderId;
		}
		/// <summary>
		/// Id онлайн заказа
		/// </summary>
		public int OnlineOrderId { get; set; }

		/// <summary>
		/// Списано бонусов
		/// </summary>
		public int BonusesWrittenOff { get; set; }

		/// <summary>
		/// Бонусов к начислению
		/// </summary>
		public int? BonusesToEarn { get; set; }

		/// <summary>
		/// Создаёт информацию о созданном онлайн-заказе по результату его создания
		/// </summary>
		/// <param name="data">Результат создания онлайн-заказа</param>
		/// <returns>Информация о созданном онлайн-заказе</returns>
		public static CreatedOnlineOrder Create(CreatedOnlineOrderResult data) => new CreatedOnlineOrder(data.OnlineOrderId)
		{
			BonusesWrittenOff = data.BonusesWrittenOff,
			BonusesToEarn = data.BonusesToEarn
		};
	}
}
