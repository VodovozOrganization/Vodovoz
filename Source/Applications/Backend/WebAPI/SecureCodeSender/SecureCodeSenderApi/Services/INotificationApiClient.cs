using System.Threading;
using System.Threading.Tasks;

namespace SecureCodeSenderApi.Services
{
	/// <summary>
	/// Клиент синхронной отправки кодов через сервис уведомлений
	/// </summary>
	public interface INotificationApiClient
	{
		/// <summary>
		/// Отправляет код через каскад каналов сервиса уведомлений
		/// </summary>
		Task<NotificationApiSendResponse> SendOtpAsync(
			NotificationApiSendRequest request,
			CancellationToken cancellationToken = default);
	}
}
