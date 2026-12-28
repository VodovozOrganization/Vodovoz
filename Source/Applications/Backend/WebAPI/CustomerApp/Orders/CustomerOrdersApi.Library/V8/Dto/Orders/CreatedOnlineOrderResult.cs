namespace CustomerOrdersApi.Library.V8.Dto.Orders
{
	/// <summary>
	/// Результат создания онлайн заказа
	/// </summary>
	public class CreatedOnlineOrderResult
	{
		/// <summary>
		/// Создаёт пустой экземпляр результата создания онлайн-заказа
		/// </summary>
		public CreatedOnlineOrderResult() { }
		private CreatedOnlineOrderResult((int OnlineOrderId, int Code) data)
		{
			OnlineOrderId = data.OnlineOrderId;
			Code = data.Code;
		}
		/// <summary>
		/// Id онлайн заказа
		/// </summary>
		public int OnlineOrderId { get; set; }
		/// <summary>
		/// Http код
		/// </summary>
		public int Code { get; set; } = 500;

		/// <summary>
		/// Списано бонусов
		/// </summary>
		public int BonusesWrittenOff { get; set; }

		/// <summary>
		/// Бонусов к начислению
		/// </summary>
		public int? BonusesToEarn { get; set; }

		/// <summary>
		/// Код ошибки бонусов
		/// </summary>
		public string ErrorCode { get; set; }

		/// <summary>
		/// Создаёт результат с идентификатором заказа и HTTP-кодом
		/// </summary>
		/// <param name="data">Пара идентификатора онлайн-заказа и HTTP-кода</param>
		public static CreatedOnlineOrderResult Create((int OnlineOrderId, int Code) data) => new CreatedOnlineOrderResult(data);

		/// <summary>
		/// Создаёт результат создания онлайн-заказа
		/// </summary>
		/// <param name="onlineOrderId">Идентификатор онлайн-заказа</param>
		/// <param name="code">HTTP-код ответа</param>
		/// <param name="bonusesWrittenOff">Списано бонусов</param>
		/// <param name="bonusesToEarn">Бонусов к начислению</param>
		/// <param name="errorCode">Код ошибки бонусов</param>
		public static CreatedOnlineOrderResult Create(
			int onlineOrderId,
			int code,
			int bonusesWrittenOff = 0,
			int? bonusesToEarn = null,
			string errorCode = null)
		{
			return new CreatedOnlineOrderResult
			{
				OnlineOrderId = onlineOrderId,
				Code = code,
				BonusesWrittenOff = bonusesWrittenOff,
				BonusesToEarn = bonusesToEarn,
				ErrorCode = errorCode
			};
		}
	}
}
