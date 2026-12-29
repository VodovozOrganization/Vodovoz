using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.MailSending;

namespace Notifications.Delivery.Email
{
	/// <summary>
	/// Отправка письма через почтовую инфраструктуру
	/// </summary>
	public interface IEmailMessageSender
	{
		/// <summary>
		/// Отправляет письмо и возвращает, подтвердил ли почтовый сервис отправку
		/// </summary>
		Task<bool> SendAsync(SendEmailMessage message, CancellationToken cancellationToken = default);
	}
}
