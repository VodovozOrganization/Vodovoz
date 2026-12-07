using Edo.Common;
using Edo.Common.Aggregation;
using System.Linq;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class TrueMarkAggregateCodeConflictExceptionTests
	{
		[Fact]
		public void Message_FewConflicts_ContainsAllConflicts()
		{
			var exception = new TrueMarkAggregateCodeConflictException(new[]
			{
				TrueMarkAggregateCodeConflictItem.WithoutOwnCodes("group-1", TrueMarkAggregateCodeKind.Group),
				TrueMarkAggregateCodeConflictItem.WithoutComposition("transport-1", TrueMarkAggregateCodeKind.Transport)
			});

			Assert.Equal(
				"Агрегатов с конфликтами: 2; Упаковка group-1: в ЧЗ в ней нет ни одного нашего кода; "
					+ "Паллета transport-1: в ЧЗ нет состава паллеты",
				exception.Message);
		}

		[Fact]
		public void Message_ManyConflicts_FitsLimitAndEndsWithNotFittedCount()
		{
			var conflicts = Enumerable.Range(1, 50)
				.Select(x => TrueMarkAggregateCodeConflictItem.WithoutOwnCodes($"group-identification-code-{x:D3}", TrueMarkAggregateCodeKind.Group))
				.ToArray();

			var exception = new TrueMarkAggregateCodeConflictException(conflicts);

			Assert.True(exception.Message.Length <= TrueMarkAggregateCodeConflictException.MaxMessageLength);
			Assert.StartsWith("Агрегатов с конфликтами: 50; ", exception.Message);

			var shownCount = conflicts.Count(x => exception.Message.Contains(x.DisplayCode));
			Assert.Equal(12, shownCount);
			Assert.EndsWith("; и ещё 38 кодов", exception.Message);
		}

		[Fact]
		public void Message_SingleConflictLongerThanLimit_FitsLimitAndShowsCount()
		{
			var longCode = new string('x', TrueMarkAggregateCodeConflictException.MaxMessageLength);

			var exception = new TrueMarkAggregateCodeConflictException(
				new[] { TrueMarkAggregateCodeConflictItem.WithoutOwnCodes(longCode, TrueMarkAggregateCodeKind.Transport) });

			Assert.True(exception.Message.Length <= TrueMarkAggregateCodeConflictException.MaxMessageLength);
			Assert.Equal("Агрегатов с конфликтами: 1; и ещё 1 код", exception.Message);
		}
	}
}
