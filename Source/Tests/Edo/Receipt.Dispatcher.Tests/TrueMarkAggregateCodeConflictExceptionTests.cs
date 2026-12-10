using Edo.Common;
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
				"Упаковка group-1: в ЧЗ в ней нет ни одного нашего кода",
				"Паллета transport-1: в ЧЗ нет состава паллеты"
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
				.Select(x => $"Упаковка group-identification-code-{x:D3}: в ЧЗ в ней нет ни одного нашего кода")
				.ToArray();

			var exception = new TrueMarkAggregateCodeConflictException(conflicts);

			Assert.True(exception.Message.Length <= TrueMarkAggregateCodeConflictException.MaxMessageLength);
			Assert.StartsWith("Агрегатов с конфликтами: 50; ", exception.Message);

			var shownCount = conflicts.Count(x => exception.Message.Contains(x));
			Assert.Equal(12, shownCount);
			Assert.EndsWith("; и ещё 38 кодов", exception.Message);
		}
	}
}
