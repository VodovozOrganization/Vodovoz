using System;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging;
using Xunit;

namespace AutoOrderCharging.Tests
{
	public class AutoOrderChargeTimelineCalculatorTests
	{
		private static IReadOnlyList<AutoOrderChargeSlot> BuildTestSlots()
		{
			var timeline = AutoOrderChargeAttemptTimeParser.Parse("D-2 11:00,D-2 18:00,D-1 09:00");

			return AutoOrderChargeTimelineCalculator.BuildSlots(timeline, new DateTime(2026, 12, 14));
		}

		[Fact]
		public void BuildSlots_AttemptNumbersAreOneBasedPositions()
		{
			var slots = BuildTestSlots();

			Assert.Equal(3, slots.Count);
			Assert.Equal(new[] { 1, 2, 3 }, slots.Select(x => x.AttemptNumber).ToArray());
			Assert.Equal(new DateTime(2026, 12, 12, 11, 0, 0), slots[0].SlotTime);
			Assert.Equal(new DateTime(2026, 12, 12, 18, 0, 0), slots[1].SlotTime);
			Assert.Equal(new DateTime(2026, 12, 13, 9, 0, 0), slots[2].SlotTime);
		}

		[Fact]
		public void GetDueAttemptNumber_NothingDue_ReturnsNull()
		{
			var slots = BuildTestSlots();
			var now = new DateTime(2026, 12, 12, 10, 59, 0);

			var due = AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, new HashSet<int>(), now);

			Assert.Null(due);
		}

		[Fact]
		public void GetDueAttemptNumber_FirstSlotDue_ReturnsOne()
		{
			var slots = BuildTestSlots();
			var now = new DateTime(2026, 12, 12, 11, 0, 0);

			var due = AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, new HashSet<int>(), now);

			Assert.Equal(1, due);
		}

		[Fact]
		public void GetDueAttemptNumber_SlotAlreadyAttempted_ReturnsNext()
		{
			var slots = BuildTestSlots();
			var attempted = new HashSet<int> { 1 };
			var now = new DateTime(2026, 12, 12, 19, 0, 0);

			var due = AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, attempted, now);

			// слот 1 израсходован, слот 2 тоже наступил - но за тик одна попытка: возвращаем самую раннюю (2)
			Assert.Equal(2, due);
		}

		[Fact]
		public void GetDueAttemptNumber_CatchUp_ReturnsEarliestMissed()
		{
			var slots = BuildTestSlots();
			var attempted = new HashSet<int> { 1, 2 };
			var now = new DateTime(2026, 12, 14, 12, 0, 0);

			var due = AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, attempted, now);

			Assert.Equal(3, due);
		}

		[Fact]
		public void GetDueAttemptNumber_AllAttempted_ReturnsNull()
		{
			var slots = BuildTestSlots();
			var attempted = new HashSet<int> { 1, 2, 3 };
			var now = new DateTime(2026, 12, 14, 12, 0, 0);

			var due = AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, attempted, now);

			Assert.Null(due);
		}

		[Fact]
		public void GetDueAttemptNumber_AttemptedAfterSlotTime_SlotStillConsumed()
		{
			// слот считается израсходованным по ЛЮБОЙ записанной попытке, даже если она записана позже момента слота
			var slots = BuildTestSlots();
			var attempted = new HashSet<int> { 1 };
			var now = new DateTime(2026, 12, 12, 17, 59, 0);

			var due = AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, attempted, now);

			Assert.Null(due);
		}
	}
}
