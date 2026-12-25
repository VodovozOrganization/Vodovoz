using System;

namespace Notifications.Delivery.TelegramGateway
{
	/// <summary>
	/// Настройки канала Telegram Gateway
	/// </summary>
	public sealed class TelegramGatewayChannelOptions
	{
		/// <summary>
		/// Длина кода, если Telegram генерирует его сам
		/// </summary>
		public int CodeLength { get; set; } = 6;

		/// <summary>
		/// Время жизни кода в секундах
		/// </summary>
		public int TtlSeconds { get; set; } = 300;
	}
}
