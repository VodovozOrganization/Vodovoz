namespace Notifications.Delivery.Email
{
	/// <summary>
	/// Настройки канала электронной почты
	/// </summary>
	public sealed class EmailChannelOptions
	{
		/// <summary>
		/// Имя отправителя
		/// </summary>
		public string FromName { get; set; } = "Уведомления";

		/// <summary>
		/// Адрес отправителя
		/// </summary>
		public string FromAddress { get; set; }

		/// <summary>
		/// Тема письма
		/// </summary>
		public string Subject { get; set; } = "Уведомление";

		/// <summary>
		/// Идентификатор инстанса базы данных для почтового сервиса
		/// </summary>
		public int InstanceId { get; set; }
	}
}
