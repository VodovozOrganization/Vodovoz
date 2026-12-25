using System.Threading.Tasks;
using NSubstitute;
using Notifications.Delivery;
using Notifications.Delivery.Sms;
using Sms.External.Interface;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class SmsNotificationChannelTests
	{
		private readonly ISmsSender _sender = Substitute.For<ISmsSender>();

		private SmsNotificationChannel CreateChannelWithMessengerPhoneRestriction() =>
			new SmsNotificationChannel(
				_sender,
				new SmsNotificationChannelOptions { AllowOnlyMessengerAccountPhones = true });

		private static NotificationRecipient RecipientRegisteredInMessengerAccounts(string phone) =>
			new NotificationRecipient(phone, phoneRegisteredInMessengerAccounts: true);

		[Fact]
		public void CanDeliver_WithRestriction_AllowsOnlyPhoneRegisteredInMessengerAccounts()
		{
			var channel = CreateChannelWithMessengerPhoneRestriction();

			Assert.True(channel.CanDeliver(RecipientRegisteredInMessengerAccounts("+79991234567")));
			Assert.False(channel.CanDeliver(NotificationRecipient.ByPhone("+79991234567")));
		}

		[Fact]
		public async Task SendAsync_NotRegisteredPhone_ReturnsNotApplicableAndDoesNotSend()
		{
			var channel = CreateChannelWithMessengerPhoneRestriction();

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				NotificationRecipient.ByPhone("+79991234567"));

			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Status);
			_sender.DidNotReceiveWithAnyArgs().SendSms(default);
		}

		[Fact]
		public async Task SendAsync_RegisteredPhone_SendsSms()
		{
			_sender.SendSms(Arg.Any<ISmsMessage>()).Returns(SmsResponseStatus.MessageAccepted);
			var channel = CreateChannelWithMessengerPhoneRestriction();
			const string phone = "+79991234567";

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientRegisteredInMessengerAccounts(phone));

			Assert.Equal(NotificationDeliveryStatus.Accepted, result.Status);
			_sender.Received(1).SendSms(Arg.Is<ISmsMessage>(m => m.MobilePhoneNumber == phone));
		}

		[Fact]
		public void CanDeliver_WithoutRestriction_AllowsAnyNumber()
		{
			var channel = new SmsNotificationChannel(_sender, new SmsNotificationChannelOptions());

			Assert.True(channel.CanDeliver(NotificationRecipient.ByPhone("+79991234567")));
		}
	}
}
