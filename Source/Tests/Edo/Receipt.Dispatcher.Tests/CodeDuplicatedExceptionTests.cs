using Edo.Common;
using System;
using System.Linq;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class CodeDuplicatedExceptionTests
	{
		private const string _separator = "; ";

		[Fact]
		public void Message_FewReasons_JoinedAsBefore()
		{
			var exception = new CodeDuplicatedException(new[] { "A", "B" });

			Assert.Equal("A; B", exception.Message);
		}

		[Fact]
		public void Message_ManyReasons_FitsLimitWithWholeReasonsAndNotShownCount()
		{
			var reasons = Enumerable.Range(1, 100)
				.Select(x => $"Код bottle-identification-code-{x:D3} уже использован в заказе 1234567")
				.ToArray();

			var exception = new CodeDuplicatedException(reasons);

			Assert.True(exception.Message.Length <= TrueMarkAggregateCodeConflictException.MaxMessageLength);

			var parts = exception.Message.Split(_separator);
			var shownReasons = parts.Take(parts.Length - 1).ToArray();
			Assert.NotEmpty(shownReasons);
			Assert.All(shownReasons, x => Assert.Contains(x, reasons));
			Assert.Equal($"и ещё {reasons.Length - shownReasons.Length} кодов", parts.Last());
		}

		[Fact]
		public void Message_SingleReasonLongerThanLimit_ShowsCountOnly()
		{
			var longReason = new string('x', TrueMarkAggregateCodeConflictException.MaxMessageLength);

			var exception = new CodeDuplicatedException(new[] { longReason });

			Assert.Equal("и ещё 1 код", exception.Message);
		}

		[Fact]
		public void Create_EmptyReasons_ArgumentException()
		{
			Assert.Throws<ArgumentException>(() => new CodeDuplicatedException(Array.Empty<string>()));
		}
	}
}
