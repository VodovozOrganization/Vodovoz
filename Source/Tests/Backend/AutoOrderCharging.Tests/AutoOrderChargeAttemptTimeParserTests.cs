using System;
using System.Linq;
using Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging;
using Xunit;

namespace AutoOrderCharging.Tests
{
	public class AutoOrderChargeAttemptTimeParserTests
	{
		[Fact]
		public void Parse_ValidTimeline_ReturnsSortedAttempts()
		{
			var timeline = AutoOrderChargeAttemptTimeParser.Parse("D-1 09:00,D-2 18:00,D-2 11:00");

			Assert.Equal(3, timeline.Count);

			// отсортировано по возрастанию момента: D-2 раньше D-1
			Assert.Equal(-2, timeline[0].DayOffset);
			Assert.Equal(new TimeSpan(11, 0, 0), timeline[0].TimeOfDay);
			Assert.Equal(-2, timeline[1].DayOffset);
			Assert.Equal(new TimeSpan(18, 0, 0), timeline[1].TimeOfDay);
			Assert.Equal(-1, timeline[2].DayOffset);
			Assert.Equal(new TimeSpan(9, 0, 0), timeline[2].TimeOfDay);
		}

		[Theory]
		[InlineData("")]
		[InlineData("   ")]
		[InlineData(null)]
		public void Parse_EmptyTimeline_ThrowsFormatException(string timeline)
		{
			Assert.Throws<FormatException>(() => AutoOrderChargeAttemptTimeParser.Parse(timeline));
		}

		[Theory]
		[InlineData("D2 11:00")] // без минуса
		[InlineData("X-2 11:00")] // не D
		[InlineData("D-2")] // без времени
		[InlineData("D-2 11")] // неполное время
		[InlineData("D-2 25:00")] // несуществующий час
		[InlineData("11:00")] // без смещения дня
		public void Parse_InvalidElement_ThrowsFormatException(string timeline)
		{
			Assert.Throws<FormatException>(() => AutoOrderChargeAttemptTimeParser.Parse(timeline));
		}

		[Fact]
		public void Parse_Duplicates_AreRemoved()
		{
			var timeline = AutoOrderChargeAttemptTimeParser.Parse("D-2 11:00,D-2 11:00,D-1 09:00");

			Assert.Equal(2, timeline.Count);
		}

		[Fact]
		public void Parse_ExtraSpaces_IsHandled()
		{
			var timeline = AutoOrderChargeAttemptTimeParser.Parse(" D-2 11:00 , D-1 09:00 ");

			Assert.Equal(2, timeline.Count);
			Assert.Equal(-2, timeline[0].DayOffset);
			Assert.Equal(-1, timeline[1].DayOffset);
		}

		[Fact]
		public void Resolve_UsesDeliveryDate()
		{
			var deliveryDate = new DateTime(2026, 12, 14, 15, 30, 0);
			var attempt = new AutoOrderChargeAttemptTime(-2, new TimeSpan(11, 0, 0));

			var resolved = attempt.Resolve(deliveryDate);

			// время попытки не зависит от времени доставки, только от её даты
			Assert.Equal(new DateTime(2026, 12, 12, 11, 0, 0), resolved);
		}
	}
}
