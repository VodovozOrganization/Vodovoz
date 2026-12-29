using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Notifications.Delivery.Telegram;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class TelegramBotNotificationChannelTests
	{
		private const string _botToken = "123456:test-token";

		private static NotificationRecipient RecipientWithTelegramAccount(string chatId = "987654") =>
			new NotificationRecipient(
				"79991234567",
				null,
				new Dictionary<NotificationChannelKind, string>
				{
					{ NotificationChannelKind.TelegramBot, chatId }
				});

		private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body) =>
			new HttpResponseMessage(statusCode)
			{
				Content = new StringContent(body, Encoding.UTF8, "application/json")
			};

		private static TelegramBotNotificationChannel CreateChannel(
			StubHttpMessageHandler handler,
			TelegramBotChannelOptions options = null) =>
			new TelegramBotNotificationChannel(
				new HttpClient(handler),
				options ?? new TelegramBotChannelOptions
				{
					BotToken = _botToken,
					BaseUrl = "https://telegram.test"
				});

		[Fact]
		public void CanDeliver_WithoutTelegramAccount_ReturnsFalse()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{}")));

			Assert.False(channel.CanDeliver(new NotificationRecipient("79991234567")));
			Assert.True(channel.CanDeliver(RecipientWithTelegramAccount()));
		}

		[Fact]
		public async Task SendAsync_Success_ReturnsMessageId()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.OK,
				"{\"ok\":true,\"result\":{\"message_id\":321}}"));
			var channel = CreateChannel(handler);

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithTelegramAccount());

			Assert.Equal(NotificationDeliveryStatus.Sent, result.Status);
			Assert.Equal("321", result.ProviderMessageId);
			Assert.Contains($"/bot{_botToken}/sendMessage", handler.LastRequest.RequestUri.ToString());
			Assert.Contains("\"chat_id\":\"987654\"", handler.LastRequestBody);
			Assert.Contains("\"text\":\"текст\"", handler.LastRequestBody);
		}

		[Fact]
		public async Task SendAsync_BotBlocked_ReturnsFailed()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.Forbidden,
				"{\"ok\":false,\"error_code\":403,\"description\":\"Forbidden: bot was blocked by the user\"}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithTelegramAccount());

			Assert.Equal(NotificationDeliveryStatus.Failed, result.Status);
			Assert.Contains("blocked", result.ErrorDescription);
			Assert.True(result.IsRecipientUnavailable);
		}

		[Fact]
		public async Task SendAsync_TooManyRequests_ReturnsRetryLaterWithDelay()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ => JsonResponse(
				HttpStatusCode.TooManyRequests,
				"{\"ok\":false,\"error_code\":429,\"description\":\"Too Many Requests\",\"parameters\":{\"retry_after\":30}}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithTelegramAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
			Assert.True(result.RetryAfterUtc.HasValue);
			Assert.True(result.RetryAfterUtc.Value > DateTime.UtcNow.AddSeconds(20));
		}

		[Fact]
		public async Task SendAsync_ServerError_ReturnsRetryLater()
		{
			var channel = CreateChannel(new StubHttpMessageHandler(_ =>
				JsonResponse(HttpStatusCode.InternalServerError, "{}")));

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithTelegramAccount());

			Assert.Equal(NotificationDeliveryStatus.RetryLater, result.Status);
		}

		[Fact]
		public async Task SendAsync_WithoutToken_ReturnsFailed()
		{
			var channel = CreateChannel(
				new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"ok\":true}")),
				new TelegramBotChannelOptions { BotToken = null, BaseUrl = "https://telegram.test" });

			var result = await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст"),
				RecipientWithTelegramAccount());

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
			var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"ok\":true}"));
			var channel = CreateChannel(handler);

			await channel.SendAsync(
				new NotificationDeliveryMessage(1, new string('я', TelegramBotNotificationChannel.MaxTextLength + 100)),
				RecipientWithTelegramAccount());

			Assert.DoesNotContain(new string('я', TelegramBotNotificationChannel.MaxTextLength + 1), handler.LastRequestBody);
		}

		[Fact]
		public async Task SendAsync_RequestsContact_AddsContactKeyboard()
		{
			var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"ok\":true}"));
			var channel = CreateChannel(handler);

			await channel.SendAsync(
				new NotificationDeliveryMessage(1, "текст", requestsContact: true),
				RecipientWithTelegramAccount());

			Assert.Contains("\"reply_markup\":", handler.LastRequestBody);
			Assert.Contains("\"request_contact\":true", handler.LastRequestBody);
		}
	}
}
