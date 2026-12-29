using System;

namespace Notifications.Delivery.Max
{
	/// <summary>
	/// Настройки канала доставки через бота MAX
	/// </summary>
	public sealed class MaxBotChannelOptions
	{
		/// <summary>
		/// Адрес API MAX
		/// </summary>
		public string BaseUrl { get; set; } = "https://platform-api2.max.ru";

		/// <summary>
		/// Токен доступа бота
		/// </summary>
		public string AccessToken { get; set; }

		/// <summary>
		/// Таймаут запроса
		/// </summary>
		public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
	}
}
