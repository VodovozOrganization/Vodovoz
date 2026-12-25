using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class NotificationCascadeTests
	{
		private static readonly NotificationRecipient _recipient = NotificationRecipient.ByPhone("+79991234567");

		private static NotificationDeliveryMessage Message(DateTime? expiredTime = null) =>
			new NotificationDeliveryMessage(1, "Текст уведомления", expiredTime);

		private static NotificationCascade CreateCascade(
			IEnumerable<NotificationChannelKind> order,
			params INotificationChannel[] channels) =>
			new NotificationCascade(new StaticNotificationChannelSettings(order), channels);

		[Fact]
		public async Task DeliverAsync_FirstChannelSent_DoesNotCallNextChannels()
		{
			var max = new RecordingChannel(NotificationChannelKind.MaxBot, () => NotificationDeliveryResult.Sent("max-1"));
			var vk = new RecordingChannel(NotificationChannelKind.VkBot, () => NotificationDeliveryResult.Sent("vk-1"));

			var result = await CreateCascade(
				new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot },
				max,
				vk)
				.DeliverAsync(Message(), _recipient);

			Assert.True(result.IsDelivered);
			Assert.Equal(NotificationChannelKind.MaxBot, result.ChannelKind);
			Assert.Equal("max-1", result.ProviderMessageId);
			Assert.Equal(1, max.Calls);
			Assert.Equal(0, vk.Calls);
			Assert.Single(result.Attempts);
		}

		[Fact]
		public async Task DeliverAsync_ChannelNotApplicable_GoesToNextChannel()
		{
			var max = new RecordingChannel(NotificationChannelKind.MaxBot, canDeliver: false);
			var vk = new RecordingChannel(NotificationChannelKind.VkBot, () => NotificationDeliveryResult.Accepted("vk-2"));

			var result = await CreateCascade(
				new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot },
				max,
				vk)
				.DeliverAsync(Message(), _recipient);

			Assert.True(result.IsDelivered);
			Assert.Equal(NotificationChannelKind.VkBot, result.ChannelKind);
			Assert.Equal(0, max.Calls);
			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Attempts.First().Status);
		}

		[Fact]
		public async Task DeliverAsync_ChannelFailed_GoesToNextChannel()
		{
			var telegram = new RecordingChannel(
				NotificationChannelKind.TelegramBot,
				() => NotificationDeliveryResult.Failed("Пользователь заблокировал бота"));
			var sms = new RecordingChannel(NotificationChannelKind.Sms, () => NotificationDeliveryResult.Accepted());

			var result = await CreateCascade(
				new[] { NotificationChannelKind.TelegramBot, NotificationChannelKind.Sms },
				telegram,
				sms)
				.DeliverAsync(Message(), _recipient);

			Assert.True(result.IsDelivered);
			Assert.Equal(NotificationChannelKind.Sms, result.ChannelKind);
			Assert.Equal(1, telegram.Calls);
			Assert.Equal(1, sms.Calls);
		}

		[Fact]
		public async Task DeliverAsync_TemporaryError_StopsCascade()
		{
			var retryAt = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
			var max = new RecordingChannel(
				NotificationChannelKind.MaxBot,
				() => NotificationDeliveryResult.RetryLater("Провайдер недоступен", retryAt));
			var vk = new RecordingChannel(NotificationChannelKind.VkBot);

			var result = await CreateCascade(
				new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot },
				max,
				vk)
				.DeliverAsync(Message(), _recipient);

			Assert.Equal(NotificationCascadeOutcome.Deferred, result.Outcome);
			Assert.Equal(NotificationChannelKind.MaxBot, result.ChannelKind);
			Assert.Equal(retryAt, result.RetryAfterUtc);
			Assert.Equal(0, vk.Calls);
			Assert.False(result.IsDelivered);
		}

		[Fact]
		public async Task DeliverAsync_AllChannelsFailed_ReturnsExhausted()
		{
			var max = new RecordingChannel(NotificationChannelKind.MaxBot, () => NotificationDeliveryResult.Failed("a"));
			var vk = new RecordingChannel(NotificationChannelKind.VkBot, () => NotificationDeliveryResult.Failed("b"));

			var result = await CreateCascade(
				new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot },
				max,
				vk)
				.DeliverAsync(Message(), _recipient);

			Assert.Equal(NotificationCascadeOutcome.Exhausted, result.Outcome);
			Assert.Equal(2, result.Attempts.Count);
			Assert.False(result.IsDelivered);
		}

		[Fact]
		public async Task DeliverAsync_ChannelEnabledButNotRegistered_IsSkipped()
		{
			var vk = new RecordingChannel(NotificationChannelKind.VkBot);

			var result = await CreateCascade(
				new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot },
				vk)
				.DeliverAsync(Message(), _recipient);

			Assert.True(result.IsDelivered);
			Assert.Equal(NotificationChannelKind.VkBot, result.ChannelKind);
			Assert.Equal(NotificationDeliveryStatus.NotApplicable, result.Attempts.First().Status);
			Assert.Contains("не зарегистрирован", result.Attempts.First().ErrorDescription);
		}

		[Fact]
		public async Task DeliverAsync_ChannelThrows_IsTreatedAsTemporaryError()
		{
			var telegram = new RecordingChannel(
				NotificationChannelKind.TelegramBot,
				() => throw new InvalidOperationException("boom"));
			var sms = new RecordingChannel(NotificationChannelKind.Sms);

			var result = await CreateCascade(
				new[] { NotificationChannelKind.TelegramBot, NotificationChannelKind.Sms },
				telegram,
				sms)
				.DeliverAsync(Message(), _recipient);

			Assert.Equal(NotificationCascadeOutcome.Deferred, result.Outcome);
			Assert.Equal(0, sms.Calls);
			Assert.Contains("boom", result.Attempts.First().ErrorDescription);
		}

		[Fact]
		public async Task DeliverAsync_ExpiredMessage_NotSent()
		{
			var sms = new RecordingChannel(NotificationChannelKind.Sms);

			var result = await CreateCascade(new[] { NotificationChannelKind.Sms }, sms)
				.DeliverAsync(Message(DateTime.UtcNow.AddHours(-1)), _recipient);

			Assert.Equal(NotificationCascadeOutcome.Expired, result.Outcome);
			Assert.Equal(0, sms.Calls);
			Assert.Empty(result.Attempts);
		}

		[Fact]
		public async Task DeliverAsync_ChannelsCalledSequentiallyInConfiguredOrder()
		{
			var order = new List<NotificationChannelKind>();

			var max = new RecordingChannel(NotificationChannelKind.MaxBot, () => NotificationDeliveryResult.Failed("Нет маршрута"))
			{
				CallOrder = order
			};
			var vk = new RecordingChannel(NotificationChannelKind.VkBot) { CallOrder = order };
			var sms = new RecordingChannel(NotificationChannelKind.Sms) { CallOrder = order };

			var result = await CreateCascade(
				new[]
				{
					NotificationChannelKind.MaxBot,
					NotificationChannelKind.VkBot,
					NotificationChannelKind.Sms
				},
				max,
				vk,
				sms)
				.DeliverAsync(Message(), _recipient);

			Assert.True(result.IsDelivered);
			Assert.Equal(new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot }, order);
			Assert.Equal(0, sms.Calls);
		}

		[Fact]
		public async Task DeliverAsync_UsesChannelOrderOfMessageType()
		{
			var sms = new RecordingChannel(NotificationChannelKind.Sms);
			var gateway = new RecordingChannel(
				NotificationChannelKind.TelegramGateway,
				() => NotificationDeliveryResult.Sent("request-1"));

			var settings = new StaticNotificationChannelSettings(
				new Dictionary<NotificationMessageType, IEnumerable<NotificationChannelKind>>
				{
					{
						NotificationMessageType.Notification,
						new[] { NotificationChannelKind.Sms }
					},
					{
						NotificationMessageType.OtpPhysical,
						new[] { NotificationChannelKind.TelegramGateway, NotificationChannelKind.Sms }
					}
				});

			var cascade = new NotificationCascade(settings, new INotificationChannel[] { sms, gateway });
			var message = new NotificationDeliveryMessage(
				1,
				"123456",
				messageType: NotificationMessageType.OtpPhysical);

			var result = await cascade.DeliverAsync(message, _recipient);

			Assert.Equal(NotificationChannelKind.TelegramGateway, result.ChannelKind);
			Assert.Equal(0, sms.Calls);
		}

		[Fact]
		public async Task DeliverAsync_SkippedChannels_AreNotCalled()
		{
			var max = new RecordingChannel(NotificationChannelKind.MaxBot, () => NotificationDeliveryResult.Sent("max-1"));
			var vk = new RecordingChannel(NotificationChannelKind.VkBot, () => NotificationDeliveryResult.Sent("vk-1"));
			var sms = new RecordingChannel(NotificationChannelKind.Sms);

			var result = await CreateCascade(
					new[]
					{
						NotificationChannelKind.MaxBot,
						NotificationChannelKind.VkBot,
						NotificationChannelKind.Sms
					},
					max,
					vk,
					sms)
				.DeliverAsync(
					Message(),
					_recipient,
					new[] { NotificationChannelKind.MaxBot, NotificationChannelKind.VkBot });

			Assert.True(result.IsDelivered);
			Assert.Equal(NotificationChannelKind.Sms, result.ChannelKind);
			Assert.Equal(0, max.Calls);
			Assert.Equal(0, vk.Calls);
			Assert.Equal(1, sms.Calls);
		}

		[Fact]
		public async Task DeliverAsync_AllChannelsSkipped_ReturnsExhausted()
		{
			var max = new RecordingChannel(NotificationChannelKind.MaxBot);

			var result = await CreateCascade(new[] { NotificationChannelKind.MaxBot }, max)
				.DeliverAsync(Message(), _recipient, new[] { NotificationChannelKind.MaxBot });

			Assert.Equal(NotificationCascadeOutcome.Exhausted, result.Outcome);
			Assert.Equal(0, max.Calls);
			Assert.Empty(result.Attempts);
		}

		[Fact]
		public async Task DeliverAsync_RecipientUnavailable_FlagIsPropagatedToAttempt()
		{
			var telegram = new RecordingChannel(
				NotificationChannelKind.TelegramBot,
				() => NotificationDeliveryResult.Failed("Forbidden: bot was blocked", recipientUnavailable: true));
			var sms = new RecordingChannel(NotificationChannelKind.Sms, () => NotificationDeliveryResult.Accepted());

			var result = await CreateCascade(
					new[] { NotificationChannelKind.TelegramBot, NotificationChannelKind.Sms },
					telegram,
					sms)
				.DeliverAsync(Message(), _recipient);

			Assert.True(result.IsDelivered);
			Assert.True(result.Attempts.First().IsRecipientUnavailable);
			Assert.False(result.Attempts.Last().IsRecipientUnavailable);
		}

		[Fact]
		public async Task DeliverAsync_Cancelled_Throws()
		{
			var sms = new RecordingChannel(NotificationChannelKind.Sms);
			var cancellationTokenSource = new CancellationTokenSource();
			cancellationTokenSource.Cancel();

			await Assert.ThrowsAsync<OperationCanceledException>(() => CreateCascade(
					new[] { NotificationChannelKind.Sms },
					sms)
				.DeliverAsync(Message(), _recipient, cancellationTokenSource.Token));

			Assert.Equal(0, sms.Calls);
		}
	}
}
