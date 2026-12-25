using System.Threading;
using System.Threading.Tasks;
using Notifications.Delivery;

namespace CustomerNotificationsWorker.Web
{
	/// <summary>
	/// Ответ клиенту от имени бота: подтверждение привязки, подсказки по командам
	/// </summary>
	public interface IMessengerReplySender
	{
		/// <summary>
		/// Отправляет текст в канал конкретному пользователю мессенджера
		/// </summary>
		Task SendAsync(
			NotificationChannelKind channelKind,
			string externalUserId,
			string text,
			CancellationToken cancellationToken = default,
			bool requestContact = false);
	}
}
