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

		[Fact]
		public void HasCompositionChanges_IgnoresDecimalScale()
		{
			var snapshotLine = CreateLine();
			snapshotLine.Quantity = 2.00000m;
			snapshotLine.BasePricePerItem = 497.00m;

			var currentLine = CreateLine();
			currentLine.Quantity = 2m;
			currentLine.BasePricePerItem = 497m;

			var snapshot = CreateState(new List<MindboxOnlineOrderStateLine> { snapshotLine });
			var current = CreateState(new List<MindboxOnlineOrderStateLine> { currentLine });

			Assert.False(MindboxOnlineOrderStateComparer.HasCompositionChanges(snapshot, current));
		}

		[Fact]
		public void HasCompositionChanges_DetectsQuantityChange()
		{
			var snapshotLine = CreateLine();
			snapshotLine.Quantity = 2.00000m;

			var currentLine = CreateLine();
			currentLine.Quantity = 1.00000m;

			var snapshot = CreateState(new List<MindboxOnlineOrderStateLine> { snapshotLine });
			var current = CreateState(new List<MindboxOnlineOrderStateLine> { currentLine });

			Assert.True(MindboxOnlineOrderStateComparer.HasCompositionChanges(snapshot, current));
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
