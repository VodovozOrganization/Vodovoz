using System.Collections.Generic;
using Mindbox.Library.Services;
using Xunit;

namespace Mindbox.Library.Tests
{
	public sealed class MindboxOnlineOrderStateComparerTests
	{
		[Fact]
		public void HasCompositionChanges_IgnoresNullLines()
		{
			var snapshot = CreateState(new List<MindboxOnlineOrderStateLine>
			{
				null,
				CreateLine()
			});
			var current = CreateState(new List<MindboxOnlineOrderStateLine>
			{
				CreateLine()
			});

			Assert.False(MindboxOnlineOrderStateComparer.HasCompositionChanges(snapshot, current));
		}

		private static MindboxOnlineOrderState CreateState(
			List<MindboxOnlineOrderStateLine> lines)
		{
			return new MindboxOnlineOrderState
			{
				Status = MindboxOrderLineStatus.OrderCompleted,
				DeliveryCost = 300m,
				TotalPrice = 797m,
				Lines = lines
			};
		}

		private static MindboxOnlineOrderStateLine CreateLine()
		{
			return new MindboxOnlineOrderStateLine
			{
				LineId = "1",
				LineNumber = 1,
				ProductId = "product_1",
				Quantity = 1m,
				BasePricePerItem = 497m,
				BonusesWrittenOff = 3,
				Status = MindboxOrderLineStatus.OrderCompleted
			};
		}
	}
}
