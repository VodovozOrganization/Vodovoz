using System;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Sale;
using VodovozBusiness.Domain.Orders;
using Xunit;

namespace AutoOrderCharging.Tests
{
	public class AutoOrderChargeScheduleSelectorTests
	{
		private const string _timeline = "D-2 11:00,D-2 18:00,D-1 09:00";

		private class TestSettings : IAutoOrderChargingSettings
		{
			public bool IsEnabled => true;

			public string AttemptsTimeline { get; set; }

			public int ResourceLockTimeoutSeconds => 30;
		}

		private static AutoOrderChargeScheduleSelector CreateSelector(string timeline) =>
			new AutoOrderChargeScheduleSelector(
				NullLogger<AutoOrderChargeScheduleSelector>.Instance,
				new TestSettings { AttemptsTimeline = timeline });

		private static OnlineOrder CreateOrder(DateTime deliveryDate) =>
			new OnlineOrderV2
			{
				Id = 1,
				DeliveryDate = deliveryDate
			};

		[Fact]
		public void GetDueAttemptNumber_FirstSlotDue_ReturnsFirstAttempt()
		{
			// доставка 01.12: слоты 29.11 11:00, 29.11 18:00, 30.11 09:00 - все уже прошли
			var order = CreateOrder(new DateTime(2026, 12, 1));
			var now = new DateTime(2026, 11, 30, 11, 30, 0);

			var due = CreateSelector(_timeline).GetDueAttemptNumber(order, Enumerable.Empty<int>(), now);

			Assert.Equal(1, due);
		}

		[Fact]
		public void GetDueAttemptNumber_CatchUp_ReturnsEarliestUnattempted()
		{
			// попытка 1 уже записана - берём самую раннюю ненаписанную просроченную
			var order = CreateOrder(new DateTime(2026, 12, 1));
			var now = new DateTime(2026, 11, 30, 19, 0, 0);

			var due = CreateSelector(_timeline).GetDueAttemptNumber(order, new[] { 1 }, now);

			Assert.Equal(2, due);
		}

		[Fact]
		public void GetDueAttemptNumber_NoSlotsDue_ReturnsNull()
		{
			// ни один слот ещё не наступил
			var order = CreateOrder(new DateTime(2026, 12, 1));
			var now = new DateTime(2026, 11, 29, 10, 0, 0);

			var due = CreateSelector(_timeline).GetDueAttemptNumber(order, Enumerable.Empty<int>(), now);

			Assert.Null(due);
		}

		[Fact]
		public void GetDueAttemptNumber_AllAttemptsRecorded_ReturnsNull()
		{
			var order = CreateOrder(new DateTime(2026, 12, 1));
			var now = new DateTime(2026, 12, 1, 0, 0, 0);

			var due = CreateSelector(_timeline).GetDueAttemptNumber(order, new[] { 1, 2, 3 }, now);

			Assert.Null(due);
		}

		[Fact]
		public void GetDueAttemptNumber_NoDeliveryDate_ReturnsNull()
		{
			var order = CreateOrder(default);
			var now = new DateTime(2026, 11, 30, 11, 30, 0);

			var due = CreateSelector(_timeline).GetDueAttemptNumber(order, Enumerable.Empty<int>(), now);

			Assert.Null(due);
		}

		[Fact]
		public void GetTimelineAttemptsCount_ValidTimeline_ReturnsCount()
		{
			Assert.Equal(3, CreateSelector(_timeline).GetTimelineAttemptsCount());
		}

		[Fact]
		public void GetTimelineAttemptsCount_InvalidTimeline_ReturnsZero()
		{
			Assert.Equal(0, CreateSelector("не таймлайн").GetTimelineAttemptsCount());
		}
	}
}
