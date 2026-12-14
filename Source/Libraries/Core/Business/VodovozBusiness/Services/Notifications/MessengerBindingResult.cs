namespace Vodovoz.Services.Notifications
{
	/// <summary>
	/// Результат попытки привязать мессенджер к клиенту
	/// </summary>
	public enum MessengerBindingResult
	{
		/// <summary>
		/// Привязка создана или обновлена
		/// </summary>
		Bound,

		/// <summary>
		/// Токен не найден
		/// </summary>
		UnknownToken,

		/// <summary>
		/// Токен уже использован или истёк
		/// </summary>
		TokenExpired,

		/// <summary>
		/// По номеру телефона не нашли клиента
		/// </summary>
		PhoneNotFound,

		/// <summary>
		/// Не заполнены обязательные данные запроса
		/// </summary>
		InvalidRequest
	}
}
