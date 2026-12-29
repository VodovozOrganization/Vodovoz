using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Notifications.Delivery.Max;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class MaxBotNotificationChannelTests
	{
		private const string _accessToken = "test-token";

		private static NotificationRecipient RecipientWithMaxAccount(string userId = "42") =>
			new NotificationRecipient(
				"79991234567",
				null,
				new Dictionary<NotificationChannelKind, string>
				{
					{ NotificationChannelKind.MaxBot, userId }
				});

		private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body) =>
			new HttpResponseMessage(statusCode)
			{
				Content = new StringContent(body, Encoding.UTF8, "application/json")
			};

		private static MaxBotNotificationChannel CreateChannel(
			StubHttpMessageHandler handler,
			MaxBotChannelOptions options = null) =>
			new MaxBotNotificationChannel(
				new HttpClient(handler),
				options ?? new MaxBotChannelOptions
				{
					AccessToken = _accessToken,
					BaseUrl = "https://max.test"
				});

		[Fact]
		public void CanDeliver_WithoutMaxAccount_ReturnsFalse()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}")));

			Assert.False(channel.CanDeliver(new NotificationRecipient("79991234567")));
			Assert.True(channel.CanDeliver(RecipientWithMaxAccount()));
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
		public async Task SendAsync_Success_ReturnsProviderMessageId()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.OK,
				"{\"message\":{\"body\":{\"mid\":\"mid-1\",\"text\":\"текст\"}}}"));
			var channel = CreateChannel(handler);

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithMaxAccount());

			Assert.Equal(NotificationDeliveryStatus.Sent, result.Status);
			Assert.Equal("mid-1", result.ProviderMessageId);
			Assert.Contains("user_id=42", handler.LastRequest.RequestUri.ToString());
			Assert.Equal(_accessToken, handler.LastRequest.Headers.Authorization.ToString());
			Assert.Contains("\"text\":\"текст\"", handler.LastRequestBody);
		}

		[Fact]
		public async Task SendAsync_Forbidden_ReturnsFailed()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.Forbidden,
				"{\"code\":\"chat.denied\",\"message\":\"bot was blocked\"}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithMaxAccount());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
			Assert.Contains("chat.denied", result.ErrorDescription);
			Assert.True(result.IsRecipientUnavailable);
		}

		[Fact]
		public async Task SendAsync_TooManyRequests_ReturnsRetryLater()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ =>
			{
				var response = JsonResponse(HttpStatusCode.TooManyRequests, "{}");
				response.Headers.Add("Retry-After", "60");

				return response;
			}));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithMaxAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
			Assert.True(result.RetryAfterUtc.HasValue);
		}

		[Fact]
		public async Task SendAsync_ServerError_ReturnsRetryLater()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ =>
				JsonResponse(HttpStatusCode.InternalServerError, "{}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithMaxAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}

		[Fact]
		public async Task SendAsync_SuccessFalseInBody_ReturnsFailed()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.OK,
				"{\"success\":false,\"code\":\"proto.payload\",\"message\":\"bad payload\"}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithMaxAccount());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
			Assert.Contains("proto.payload", result.ErrorDescription);
		}

		[Fact]
		public async Task SendAsync_LongText_IsTruncatedToMaxLength()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}"));
			var channel = CreateChannel(handler);

			await channel.SendAsync(
				new NotificationDeliveryMessage(1, new string('я', MaxBotNotificationChannel.MaxTextLength + 500)),
				RecipientWithMaxAccount());

			Assert.DoesNotContain(new string('я', MaxBotNotificationChannel.MaxTextLength + 1), handler.LastRequestBody);
		}

		[Fact]
		public async Task SendAsync_WithoutToken_ReturnsFailed()
		{
			var channel = CreateChannel(
				new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}")),
				new MaxBotChannelOptions { AccessToken = null, BaseUrl = "https://max.test" });

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithMaxAccount());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
		}

		[Fact]
		public async Task SendAsync_RequestsContact_AddsInlineKeyboardAttachment()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}"));
			var channel = CreateChannel(handler);

			await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст", requestsContact: true),
				RecipientWithMaxAccount());

			Assert.Contains("\"type\":\"inline_keyboard\"", handler.LastRequestBody);
			Assert.Contains("\"type\":\"request_contact\"", handler.LastRequestBody);
		}
	}
}
