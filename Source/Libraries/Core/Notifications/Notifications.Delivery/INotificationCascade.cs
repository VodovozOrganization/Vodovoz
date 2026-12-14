using System.Threading;
using System.Threading.Tasks;

namespace Notifications.Delivery
{
	/// <summary>
	/// Каскадная доставка уведомления: последовательно пробует каналы,
	/// пока какой-нибудь из них не подтвердит отправку.
	/// </summary>
	public interface INotificationCascade
	{
		/// <summary>
		/// Пытается доставить сообщение получателю по каскаду каналов
		/// </summary>
		/// <param name="message">Сообщение</param>
		/// <param name="recipient">Получатель</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task<NotificationCascadeResult> DeliverAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default);
	}
}
