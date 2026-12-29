using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery
{
	/// <summary>
	/// Канал доставки уведомлений: бот MAX, бот ВК, бот Telegram, VK Notify, MAX для бизнеса, СМС.
	/// </summary>
	/// <remarks>
	/// Канал отправляет одно сообщение одному получателю и обязан вернуть статус отправки.
	/// Каскад вызывает каналы строго последовательно и никогда не отправляет в два канала одновременно.
	/// </remarks>
	public interface INotificationChannel
	{
		/// <summary>
		/// Тип канала
		/// </summary>
		NotificationChannelKind Kind { get; }

		/// <summary>
		/// Может ли канал доставить сообщение этому получателю:
		/// есть ли привязка к мессенджеру или номер телефона.
		/// </summary>
		bool CanDeliver(NotificationRecipient recipient);

		/// <summary>
		/// Отправляет сообщение и возвращает статус отправки
		/// </summary>
		/// <param name="message">Сообщение</param>
		/// <param name="recipient">Получатель</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task<NotificationDeliveryResult> SendAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default);
	}
}
