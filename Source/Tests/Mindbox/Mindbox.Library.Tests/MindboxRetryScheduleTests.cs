using System;
using System.Linq;
using Mindbox.Library.Services;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxRetryScheduleTests
	{
		[Fact]
		public void BuildIntervals_AddsIntervalForAllMaxHours()
		{
			var intervals = MindboxRetrySchedule.BuildIntervals("1,5,15,60", 10, 24);

			Assert.Equal(148, intervals.Length);
			Assert.Equal(new[] { 1d, 5d, 15d, 60d }, intervals.Take(4).Select(interval => interval.TotalMinutes));
			Assert.All(intervals.Skip(4), interval => Assert.Equal(10, interval.TotalMinutes));
		}

		[Fact]
		public void BuildIntervals_UsesLongIntervalForAllMaxHours()
		{
			var intervals = MindboxRetrySchedule.BuildIntervals("1,5,15,60", 120, 24);

			Assert.Equal(16, intervals.Length);
			Assert.Equal(12, intervals.Skip(4).Count());
			Assert.All(intervals.Skip(4), interval => Assert.Equal(120, interval.TotalMinutes));
		}

		[Fact]
		public void GetMaxAttempts_MatchesIntervalsCount()
		{
			var intervals = MindboxRetrySchedule.BuildIntervals("1,5,15,60", 10, 24);

			Assert.Equal(intervals.Length, MindboxRetrySchedule.GetMaxAttempts("1,5,15,60", 10, 24));
		}

		[Fact]
		public void GetMaxInterval_ReturnsLargestInterval()
		{
			Assert.Equal(
				TimeSpan.FromMinutes(60),
				MindboxRetrySchedule.GetMaxInterval("1,5,15,60", 10, 24));
			Assert.Equal(
				TimeSpan.FromMinutes(120),
				MindboxRetrySchedule.GetMaxInterval("1,5,15,60", 120, 24));
		}

		[Fact]
		public void ParseMinutes_UsesDefaultsForEmptyOrDefaultInvalidValues()
		{
			Assert.Equal(new[] { 1, 5, 15, 60 }, MindboxRetrySchedule.ParseMinutes(""));
			Assert.Equal(new[] { 3, 7 }, MindboxRetrySchedule.ParseMinutes("3, invalid, 7"));
		}
	}
}
