using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mailjet.Api.Abstractions;
using RabbitMQ.MailSending;

namespace Notifications.Delivery.Email
{
	/// <summary>
	/// Канал доставки по электронной почте через существующую почтовую инфраструктуру.
	/// </summary>
	/// <remarks>
	/// Постановка: для кодов подтверждения юридических лиц используется только почта.
	/// </remarks>
	public sealed class EmailNotificationChannel : INotificationChannel
	{
		private readonly IEmailMessageSender _emailMessageSender;
		private readonly EmailChannelOptions _options;

		public EmailNotificationChannel(
			IEmailMessageSender emailMessageSender,
			EmailChannelOptions options)
		{
			_emailMessageSender = emailMessageSender ?? throw new ArgumentNullException(nameof(emailMessageSender));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc/>
		public NotificationChannelKind Kind => NotificationChannelKind.Email;

		/// <inheritdoc/>
		public bool CanDeliver(NotificationRecipient recipient) =>
			recipient != null && recipient.HasEmail;

		/// <inheritdoc/>
		public async Task<NotificationDeliveryResult> SendAsync(
			NotificationDeliveryMessage message,
			NotificationRecipient recipient,
			CancellationToken cancellationToken = default)
		{
			if(message is null)
			{
				throw new ArgumentNullException(nameof(message));
			}

			if(!CanDeliver(recipient))
			{
				return NotificationDeliveryResult.NotApplicable("У получателя не заполнен адрес электронной почты");
			}

			if(string.IsNullOrWhiteSpace(_options.FromAddress))
			{
				return NotificationDeliveryResult.Failed("Не настроен адрес отправителя писем");
			}

			var emailMessage = new SendEmailMessage
			{
				From = new EmailContact
				{
					Name = _options.FromName,
					Email = _options.FromAddress
				},
				To = new List<EmailContact>
				{
					new EmailContact
					{
						Name = "Уважаемый пользователь",
						Email = recipient.Email
					}
				},
				Subject = _options.Subject,
				TextPart = message.Text,
				HTMLPart = BuildHtmlPart(message.Text),
				Payload = new EmailPayload
				{
					Id = message.NotificationId,
					Trackable = false,
					InstanceId = _options.InstanceId
				},
				Attachments = new List<EmailAttachment>()
			};

			try
			{
				var isSent = await _emailMessageSender
					.SendAsync(emailMessage, cancellationToken)
					.ConfigureAwait(false);

				return isSent
					? NotificationDeliveryResult.Accepted()
					: NotificationDeliveryResult.Failed("Почтовый сервис не подтвердил отправку письма");
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				return NotificationDeliveryResult.RetryLater($"Почтовый сервис недоступен: {ex.Message}");
			}
		}

		private static string BuildHtmlPart(string text) =>
			new StringBuilder()
				.Append("<p>")
				.Append(WebUtility.HtmlEncode(text).Replace("\r\n", "<br/>").Replace("\n", "<br/>"))
				.Append("</p>")
				.ToString();
	}
}
