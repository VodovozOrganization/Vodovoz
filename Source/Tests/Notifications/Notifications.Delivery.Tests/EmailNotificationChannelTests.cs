using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Notifications.Delivery.Email;
using RabbitMQ.MailSending;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class EmailNotificationChannelTests
	{
		private readonly IEmailMessageSender _sender = Substitute.For<IEmailMessageSender>();

		private static NotificationRecipient Recipient() => NotificationRecipient.ByEmail("client@example.com");

		private EmailNotificationChannel CreateChannel(EmailChannelOptions options = null) =>
			new EmailNotificationChannel(
				_sender,
				options ?? new EmailChannelOptions
				{
					FromName = "Водовоз",
					FromAddress = "noreply@example.com",
					Subject = "Код подтверждения"
				});

		[Fact]
		public void CanDeliver_ChecksEmail()
		{
			var channel = CreateChannel();

			Assert.True(channel.CanDeliver(Recipient()));
			Assert.False(channel.CanDeliver(NotificationRecipient.ByPhone("+79991234567")));
		}

		[Fact]
		public async Task SendAsync_Success_SendsLetterWithText()
		{
			SendEmailMessage capturedMessage = null;

			_sender
				.SendAsync(Arg.Do<SendEmailMessage>(message => capturedMessage = message), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult(true));

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(42, "Код подтверждения: 123456", messageType: NotificationMessageType.OtpLegal),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.Accepted, result.Status);
			Assert.NotNull(capturedMessage);
			Assert.Equal("client@example.com", capturedMessage.To.First().Email);
			Assert.Equal("noreply@example.com", capturedMessage.From.Email);
			Assert.Equal("Код подтверждения", capturedMessage.Subject);
			Assert.Equal("Код подтверждения: 123456", capturedMessage.TextPart);
			Assert.Contains("123456", capturedMessage.HTMLPart);
			Assert.Equal(42, capturedMessage.Payload.Id);
		}

		[Fact]
		public async Task SendAsync_SenderRejects_ReturnsFailed()
		{
			_sender
				.SendAsync(Arg.Any<SendEmailMessage>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult(false));

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(42, "Код подтверждения: 123456", messageType: NotificationMessageType.OtpLegal),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
		}

		[Fact]
		public async Task SendAsync_SenderThrows_ReturnsRetryLater()
		{
			_sender
				.SendAsync(Arg.Any<SendEmailMessage>(), Arg.Any<CancellationToken>())
				.Returns<Task<bool>>(_ => throw new InvalidOperationException("broker is down"));

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(42, "Код подтверждения: 123456", messageType: NotificationMessageType.OtpLegal),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}

		[Fact]
		public async Task SendAsync_WithoutEmail_ReturnsNotApplicable()
		{
			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(42, "Код подтверждения: 123456", messageType: NotificationMessageType.OtpLegal),
				NotificationRecipient.ByPhone("+79991234567"));

			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Status);
		}

		[Fact]
		public async Task SendAsync_WithoutFromAddress_ReturnsFailed()
		{
			var result = await CreateChannel(new EmailChannelOptions { FromAddress = null }).SendAsync(
				new NotificationDeliveryMessage(42, "Код подтверждения: 123456", messageType: NotificationMessageType.OtpLegal),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
		}
	}
}
