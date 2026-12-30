using System;
using Mindbox.Library.Services;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxOnlineOrderSyncRetryPolicyTests
	{
		[Fact]
		public void ShortRetryIntervals_AreShortAndLimited()
		{
			Assert.Equal(
				new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5) },
				MindboxOnlineOrderSyncRetryPolicy.ShortRetryIntervals);
			Assert.Equal(2, MindboxOnlineOrderSyncRetryPolicy.MaxShortRetries);
		}
	}
}
