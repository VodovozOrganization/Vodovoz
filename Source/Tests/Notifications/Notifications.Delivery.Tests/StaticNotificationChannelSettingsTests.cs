using System;
using System.Collections.Generic;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class StaticNotificationChannelSettingsTests
	{
		[Fact]
		public void Ctor_DuplicateChannels_Throws()
		{
			Assert.Throws<ArgumentException>(() => new StaticNotificationChannelSettings(
				new[]
				{
					NotificationChannelKind.MaxBot,
					NotificationChannelKind.MaxBot
				}));
		}

		[Fact]
		public void Ctor_ZeroAttempts_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new StaticNotificationChannelSettings(
				new[] { NotificationChannelKind.Sms },
				maxAttemptsPerChannel: 0));
		}

		[Fact]
		public void Default_ReturnsChannelsInCascadeOrder()
		{
			var order = StaticNotificationChannelSettings
				.Default()
				.GetChannelOrder(NotificationMessageType.Notification);

			Assert.Equal(
				new[]
				{
					NotificationChannelKind.MaxBot,
					NotificationChannelKind.VkBot,
					NotificationChannelKind.TelegramBot,
					NotificationChannelKind.Sms
				},
				order);
		}

		[Fact]
		public void Default_ForOtpPhysical_IncludesTelegramGateway()
		{
			var order = StaticNotificationChannelSettings
				.Default()
				.GetChannelOrder(NotificationMessageType.OtpPhysical);

			Assert.Equal(
				new[]
				{
					NotificationChannelKind.MaxBot,
					NotificationChannelKind.VkBot,
					NotificationChannelKind.TelegramBot,
					NotificationChannelKind.TelegramGateway,
					NotificationChannelKind.Sms
				},
				order);
		}

		[Fact]
		public void Default_ForOtpLegal_OnlyEmail()
		{
			var order = StaticNotificationChannelSettings
				.Default()
				.GetChannelOrder(NotificationMessageType.OtpLegal);

			Assert.Equal(new[] { NotificationChannelKind.Email }, order);
		}

		[Fact]
		public void Ctor_PerTypeOrders_ReturnsOrderOfRequestedType()
		{
			var settings = new StaticNotificationChannelSettings(
				new Dictionary<NotificationMessageType, IEnumerable<NotificationChannelKind>>
				{
					{
						NotificationMessageType.Notification,
						new[] { NotificationChannelKind.Sms }
					},
					{
						NotificationMessageType.OtpPhysical,
						new[] { NotificationChannelKind.TelegramGateway }
					}
				});

			Assert.Equal(
				new[] { NotificationChannelKind.TelegramGateway },
				settings.GetChannelOrder(NotificationMessageType.OtpPhysical));
			Assert.Equal(
				new[] { NotificationChannelKind.Sms },
				settings.GetChannelOrder(NotificationMessageType.OtpLegal));
		}

		[Fact]
		public void Ctor_NullOrder_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new StaticNotificationChannelSettings(
				(IEnumerable<NotificationChannelKind>)null));
		}
	}
}
