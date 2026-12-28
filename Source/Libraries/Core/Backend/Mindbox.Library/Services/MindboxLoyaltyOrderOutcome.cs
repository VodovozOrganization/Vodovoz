namespace Mindbox.Library.Services
{
	/// <summary>
	/// Результат создания заказа с бонусами в Mindbox
	/// </summary>
	public enum MindboxLoyaltyOrderOutcome
	{
		/// <summary>
		/// Заказ успешно создан
		/// </summary>
		Success = 0,

		/// <summary>
		/// Изменилась сумма списания бонусов
		/// </summary>
		BonusesChanged = 1,

		/// <summary>
		/// Сервис Mindbox временно недоступен
		/// </summary>
		ServiceUnavailable = 2,

		/// <summary>
		/// Неверная конфигурация контура Mindbox
		/// </summary>
		ConfigurationError = 3,

		/// <summary>
		/// Нет доступа к операции Mindbox
		/// </summary>
		Unauthorized = 4,

		/// <summary>
		/// Операция или заказ не найдены в Mindbox
		/// </summary>
		NotFound = 5,

		/// <summary>
		/// Ошибка протокола или данных запроса Mindbox
		/// </summary>
		ProtocolError = 6
	}
}
