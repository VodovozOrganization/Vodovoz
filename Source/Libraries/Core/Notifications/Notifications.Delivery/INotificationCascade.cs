using System.Collections.Generic;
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

		/// <summary>
		/// Пытается доставить сообщение, пропуская указанные каналы.
		/// Нужно для повтора отложенного уведомления: уже пройденные каналы повторно не пробуются.
		/// </summary>
		/// <param name="message">Сообщение</param>
		/// <param name="recipient">Получатель</param>
		/// <param name="skipChannels">Каналы, которые нужно пропустить</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task<NotificationCascadeResult> DeliverAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			IReadOnlyCollection<NotificationChannelKind> skipChannels,
			CancellationToken cancellationToken = default);
	}
}
