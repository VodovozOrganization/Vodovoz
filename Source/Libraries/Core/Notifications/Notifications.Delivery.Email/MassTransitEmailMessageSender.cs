using System;
using System.Threading;
using System.Threading.Tasks;
using MassTransit;
using RabbitMQ.EmailSending.Contracts;
using RabbitMQ.MailSending;

namespace Notifications.Delivery.Email
{
	/// <summary>
	/// Отправляет письмо через RabbitMQ.MailSending: запрос в шину и ответ <see cref="SentEmailResponse"/>
	/// </summary>
	public sealed class MassTransitEmailMessageSender : IEmailMessageSender
	{
		private readonly IRequestClient<SendEmailMessage> _client;

		public MassTransitEmailMessageSender(IRequestClient<SendEmailMessage> client)
		{
			_client = client ?? throw new ArgumentNullException(nameof(client));
		}

		/// <inheritdoc/>
		public async Task<bool> SendAsync(SendEmailMessage message, CancellationToken cancellationToken = default)
		{
			if(message is null)
			{
				throw new ArgumentNullException(nameof(message));
			}

			var response = await _client
				.GetResponse<SentEmailResponse>(message, cancellationToken)
				.ConfigureAwait(false);

			return response.Message.Sent;
		}
	}
}
