using System.Collections.Generic;

namespace Notifications.Delivery
{
	/// <summary>
	/// Настройки каскада: порядок каналов по типу сообщения, их включённость и число попыток на канал.
	/// </summary>
	public interface INotificationChannelSettings
	{
		/// <summary>
		/// Порядок каналов каскада для указанного типа сообщения.
		/// В списке только включённые каналы. Каналы, которых нет в списке, не используются вообще.
		/// </summary>
		IReadOnlyList<NotificationChannelKind> GetChannelOrder(NotificationMessageType messageType);

		/// <summary>
		/// Сколько раз пробуем один и тот же канал, прежде чем перейти к следующему
		/// </summary>
		int MaxAttemptsPerChannel { get; }
	}
}
