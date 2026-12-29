using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Notifications.Delivery.Vk;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class VkBotNotificationChannelTests
	{
		private const string _accessToken = "vk-token";

		private static NotificationRecipient RecipientWithVkAccount(string peerId = "12345") =>
			new NotificationRecipient(
				"79991234567",
				null,
				new Dictionary<NotificationChannelKind, string>
				{
					{ NotificationChannelKind.VkBot, peerId }
				});

		private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body) =>
			new HttpResponseMessage(statusCode)
			{
				Content = new StringContent(body, Encoding.UTF8, "application/json")
			};

		private static VkBotNotificationChannel CreateChannel(
			StubHttpMessageHandler handler,
			VkBotChannelOptions options = null) =>
			new VkBotNotificationChannel(
				new HttpClient(handler),
				options ?? new VkBotChannelOptions
				{
					AccessToken = _accessToken,
					BaseUrl = "https://vk.test/method"
				});

		[Fact]
		public void CanDeliver_WithoutVkAccount_ReturnsFalse()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}")));

			Assert.False(channel.CanDeliver(new NotificationRecipient("79991234567")));
			Assert.True(channel.CanDeliver(RecipientWithVkAccount()));
		}

		[Fact]
		public async Task SendAsync_Success_ReturnsMessageId()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"response\":123}"));
			var channel = CreateChannel(handler);

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithVkAccount());

			Assert.Equal(NotificationDeliveryStatus.Sent, result.Status);
			Assert.Equal("123", result.ProviderMessageId);
			Assert.Contains("messages.send", handler.LastRequest.RequestUri.ToString());
			Assert.Contains("peer_id=12345", handler.LastRequestBody);
			Assert.Contains("access_token=vk-token", handler.LastRequestBody);
			Assert.Contains("random_id=", handler.LastRequestBody);
		}

		[Fact]
		public async Task SendAsync_MessageNotAllowed_ReturnsFailed()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.OK,
				"{\"error\":{\"error_code\":901,\"error_msg\":\"No permission to send message\"}}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithVkAccount());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
			Assert.Contains("901", result.ErrorDescription);
			Assert.True(result.IsRecipientUnavailable);
		}

		[Fact]
		public async Task SendAsync_TooManyRequests_ReturnsRetryLater()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.OK,
				"{\"error\":{\"error_code\":6,\"error_msg\":\"Too many requests per second\"}}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithVkAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}

		[Fact]
		public async Task SendAsync_InternalServerError_ReturnsRetryLater()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ =>
				JsonResponse(HttpStatusCode.InternalServerError, "{}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithVkAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}

		[Fact]
		public async Task SendAsync_WithoutToken_ReturnsFailed()
		{
			var channel = CreateChannel(
				new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"response\":1}")),
				new VkBotChannelOptions { AccessToken = null, BaseUrl = "https://vk.test/method" });

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithVkAccount());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
		}

		[Fact]
		public async Task SendAsync_WithoutAccount_ReturnsNotApplicable()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				new NotificationRecipient("79991234567"));

			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Status);
		}

		[Fact]
		public async Task SendAsync_LongText_IsTruncated()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"response\":1}"));
			var channel = CreateChannel(handler);

			await channel.SendAsync(
				new NotificationDeliveryMessage(1, new string('я', VkBotNotificationChannel.MaxTextLength + 100)),
				RecipientWithVkAccount());

			Assert.DoesNotContain(new string('я', VkBotNotificationChannel.MaxTextLength + 1), handler.LastRequestBody);
		}

		[Fact]
		public async Task SendAsync_BrokenJson_ReturnsRetryLater()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ =>
				JsonResponse(HttpStatusCode.OK, "not a json")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithVkAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}
	}
}
