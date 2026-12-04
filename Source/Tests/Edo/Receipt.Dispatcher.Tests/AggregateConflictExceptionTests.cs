using Edo.Common;
using Edo.Common.Aggregation;
using System.Linq;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class AggregateConflictExceptionTests
	{
		[Fact]
		public void Message_FewConflicts_ContainsAllConflicts()
		{
			var exception = new AggregateConflictException(new[]
			{
				AggregateConflictItem.GroupWithoutOwnBottles("group-1"),
				AggregateConflictItem.TransportWithoutComposition("transport-1")
			});

			Assert.Equal(
				"Агрегатов с конфликтами: 2; Упаковка group-1: в ЧЗ в ней нет ни одной нашей бутылки; "
					+ "Паллета transport-1: в ЧЗ нет состава паллеты",
				exception.Message);
		}

		[Fact]
		public void Message_ManyConflicts_FitsLimitAndEndsWithNotFittedCount()
		{
			var conflicts = Enumerable.Range(1, 50)
				.Select(x => AggregateConflictItem.GroupWithoutOwnBottles($"group-identification-code-{x:D3}"))
				.ToArray();

			var exception = new AggregateConflictException(conflicts);

			Assert.True(exception.Message.Length <= AggregateConflictException.MaxMessageLength);
			Assert.StartsWith("Агрегатов с конфликтами: 50; ", exception.Message);

			var shownCount = conflicts.Count(x => exception.Message.Contains(x.AggregateCode));
			Assert.Equal(12, shownCount);
			Assert.EndsWith("; и ещё 38 кодов", exception.Message);
		}

		[Fact]
		public void Message_SingleConflictLongerThanLimit_FitsLimitAndShowsCount()
		{
			var longCode = new string('x', AggregateConflictException.MaxMessageLength);

			var exception = new AggregateConflictException(new[] { AggregateConflictItem.TransportWithoutOwnCodes(longCode) });

			Assert.True(exception.Message.Length <= AggregateConflictException.MaxMessageLength);
			Assert.Equal("Агрегатов с конфликтами: 1; и ещё 1 код", exception.Message);
		}
	}
}
