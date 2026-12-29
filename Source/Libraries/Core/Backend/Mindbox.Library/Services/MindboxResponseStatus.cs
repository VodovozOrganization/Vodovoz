namespace Mindbox.Library.Services
{
	/// <summary>
	/// Статус ответа Mindbox
	/// </summary>
	public enum MindboxResponseStatus
	{
		/// <summary>
		/// Статус не распознан
		/// </summary>
		Unknown = 0,

		/// <summary>
		/// Операция выполнена успешно
		/// </summary>
		Success = 1,

		/// <summary>
		/// Транзакция уже была обработана
		/// </summary>
		TransactionAlreadyProcessed = 2,

		/// <summary>
		/// Ошибка валидации запроса
		/// </summary>
		ValidationError = 3,

		/// <summary>
		/// Цена заказа изменилась
		/// </summary>
		PriceHasBeenChanged = 4
	}
}
