using System;

namespace Notifications.Delivery.Telegram
{
	/// <summary>
	/// Настройки канала доставки через бота Telegram
	/// </summary>
	public sealed class TelegramBotChannelOptions
	{
		/// <summary>
		/// Адрес Bot API
		/// </summary>
		public string BaseUrl { get; set; } = "https://api.telegram.org";

		/// <summary>
		/// Токен бота, полученный у BotFather
		/// </summary>
		public string BotToken { get; set; }

		/// <summary>
		/// Режим разметки: null — обычный текст, иначе markdown или html
		/// </summary>
		public string ParseMode { get; set; }

		/// <summary>
		/// Таймаут запроса
		/// </summary>
		public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
	}
}
