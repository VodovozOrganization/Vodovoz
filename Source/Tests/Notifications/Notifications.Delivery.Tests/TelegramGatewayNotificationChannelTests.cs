using System;
using System.Threading.Tasks;
using NSubstitute;
using Notifications.Delivery.TelegramGateway;
using Telegram.Contracts.Requests;
using Telegram.Contracts.Response;
using Telegram.GatewayApi.Client;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class TelegramGatewayNotificationChannelTests
	{
		private readonly ITelegramGatewayApiClient _client = Substitute.For<ITelegramGatewayApiClient>();

		private static NotificationRecipient Recipient() => NotificationRecipient.ByPhone("+79991234567");

		private TelegramGatewayNotificationChannel CreateChannel() =>
			new TelegramGatewayNotificationChannel(_client, new TelegramGatewayChannelOptions());

		private static ResponseDto OkResponse(string requestId) =>
			new ResponseDto { Ok = true, Result = new RequestStatus { RequestId = requestId } };

		[Fact]
		public void CanDeliver_ChecksPhone()
		{
			var channel = CreateChannel();

			Assert.True(channel.CanDeliver(Recipient()));
			Assert.False(channel.CanDeliver(new NotificationRecipient()));
		}

		[Fact]
		public async Task SendAsync_Success_ReturnsGatewayRequestIdAndPassesCode()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>()).Returns(OkResponse("check-1"));
			_client.SendVerificationMessage(Arg.Any<SendVerificationMessageRequest>()).Returns(OkResponse("send-1"));

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "123456", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.Sent, result.Status);
			Assert.Equal("send-1", result.ProviderMessageId);

			await _client.Received(1).SendVerificationMessage(Arg.Is<SendVerificationMessageRequest>(request =>
				request.Code == "123456"
				&& request.CodeLength == null
				&& request.PhoneNumber == "+79991234567"
				&& request.RequestId == "check-1"));
		}

		[Fact]
		public async Task SendAsync_NonNumericText_LetsTelegramGenerateCode()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>()).Returns(OkResponse("check-1"));
			_client.SendVerificationMessage(Arg.Any<SendVerificationMessageRequest>()).Returns(OkResponse("send-1"));

			await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "Ваш код для входа", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			await _client.Received(1).SendVerificationMessage(Arg.Is<SendVerificationMessageRequest>(request =>
				request.Code == null && request.CodeLength == 6));
		}

		[Fact]
		public async Task SendAsync_TextWithCode_ExtractsCodeFromText()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>()).Returns(OkResponse("check-1"));
			_client.SendVerificationMessage(Arg.Any<SendVerificationMessageRequest>()).Returns(OkResponse("send-1"));

			await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "Код подтверждения: 123456", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			await _client.Received(1).SendVerificationMessage(Arg.Is<SendVerificationMessageRequest>(request =>
				request.Code == "123456" && request.CodeLength == null));
		}

		[Fact]
		public async Task SendAsync_CheckFailed_ReturnsFailed()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>())
				.Returns(new ResponseDto { Ok = false, Error = "PHONE_NUMBER_INVALID" });

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "123456", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
			Assert.Contains("PHONE_NUMBER_INVALID", result.ErrorDescription);
		}

		[Fact]
		public async Task SendAsync_CheckWithoutRequestId_ReturnsNotApplicable()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>())
				.Returns(new ResponseDto { Ok = true, Result = new RequestStatus() });

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "123456", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Status);
		}

		[Fact]
		public async Task SendAsync_SendFailed_ReturnsFailed()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>()).Returns(OkResponse("check-1"));
			_client.SendVerificationMessage(Arg.Any<SendVerificationMessageRequest>())
				.Returns(new ResponseDto { Ok = false, Error = "REQUEST_ID_INVALID" });

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "123456", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
		}

		[Fact]
		public async Task SendAsync_ClientThrows_ReturnsRetryLater()
		{
			_client.CheckSendAbility(Arg.Any<CheckSendAbilityRequest>())
				.Returns<Task<ResponseDto>>(_ => throw new InvalidOperationException("network error"));

			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "123456", messageType: NotificationMessageType.OtpPhysical),
				Recipient());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}

		[Fact]
		public async Task SendAsync_WithoutPhone_ReturnsNotApplicable()
		{
			var result = await CreateChannel().SendAsync(
				new NotificationDeliveryMessage(1, "123456", messageType: NotificationMessageType.OtpPhysical),
				new NotificationRecipient());

			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Status);
		}
	}
}
