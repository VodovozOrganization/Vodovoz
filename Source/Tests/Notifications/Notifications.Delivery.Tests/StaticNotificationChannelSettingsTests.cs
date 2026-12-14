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
			var order = StaticNotificationChannelSettings.Default().GetChannelOrder();

			Assert.Equal(
				new[]
				{
					NotificationChannelKind.MaxBot,
					NotificationChannelKind.VkBot,
					NotificationChannelKind.TelegramBot,
					NotificationChannelKind.VkNotify,
					NotificationChannelKind.MaxBusiness,
					NotificationChannelKind.Sms
				},
				order);
		}

		[Fact]
		public void Ctor_NullOrder_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new StaticNotificationChannelSettings(
				(IEnumerable<NotificationChannelKind>)null));
		}
	}
}
