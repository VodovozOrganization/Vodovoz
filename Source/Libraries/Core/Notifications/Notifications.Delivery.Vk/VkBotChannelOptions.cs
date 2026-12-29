using System;

namespace Notifications.Delivery.Vk
{
	/// <summary>
	/// Настройки канала доставки через сообщество ВКонтакте
	/// </summary>
	public sealed class VkBotChannelOptions
	{
		/// <summary>
		/// Адрес API ВКонтакте
		/// </summary>
		public string BaseUrl { get; set; } = "https://api.vk.ru/method";

		/// <summary>
		/// Ключ доступа сообщества с правом messages
		/// </summary>
		public string AccessToken { get; set; }

		/// <summary>
		/// Версия API
		/// </summary>
		public string ApiVersion { get; set; } = "5.131";

		/// <summary>
		/// Таймаут запроса
		/// </summary>
		public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
	}
}
