using System.Linq;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	/// <summary>
	/// Обход дерева кодов: все коды, экземплярные коды, агрегатные коды над кодами
	/// </summary>
	public class TrueMarkAnyCodeAggregateCodesTests
	{
		private int _nextId = 1;

		[Fact]
		public void GetAggregatesContaining_SkipsNeighbourGroup_InnerAggregatesFirst()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var neighbourGroup = Group(pallet);
			var taskBottle = group.InnerIdentificationCodes.First();

			var aggregates = ((TrueMarkAnyCode)pallet).GetAggregateCodesContaining(new[] { taskBottle.Id });

			Assert.Equal(new object[] { group, pallet }, aggregates.Select(ToEntity));
			Assert.DoesNotContain(aggregates, x => ReferenceEquals(ToEntity(x), neighbourGroup));
		}

		[Fact]
		public void GetAggregatesContaining_NestedPallet_InnerAggregatesFirst()
		{
			var pallet = Pallet();
			var innerPallet = Pallet(pallet);
			var group = Group(innerPallet);
			Group(innerPallet);

			var aggregates = ((TrueMarkAnyCode)pallet).GetAggregateCodesContaining(group.InnerIdentificationCodes.Select(x => x.Id));

			Assert.Equal(new object[] { group, innerPallet, pallet }, aggregates.Select(ToEntity));
		}

		[Fact]
		public void GetAggregatesContaining_BottleDirectlyInPallet_OnlyPallet()
		{
			var pallet = Pallet();
			Group(pallet);
			var bottle = Bottle();
			pallet.AddInnerIdentificationCode(bottle);

			var aggregates = ((TrueMarkAnyCode)pallet).GetAggregateCodesContaining(new[] { bottle.Id });

			Assert.Equal(new object[] { pallet }, aggregates.Select(ToEntity));
		}

		[Fact]
		public void GetAggregatesContaining_IdentificationCode_Empty()
		{
			var bottle = Bottle();

			Assert.Empty(((TrueMarkAnyCode)bottle).GetAggregateCodesContaining(new[] { bottle.Id }));
		}

		[Fact]
		public void GetAllIdentificationCodes_AllLevels()
		{
			var pallet = Pallet();
			var innerPallet = Pallet(pallet);
			var outerGroup = Group(innerPallet, bottlesCount: 1);
			var innerGroup = Group(parentGroup: outerGroup);
			var directBottle = Bottle();
			pallet.AddInnerIdentificationCode(directBottle);

			var expected = outerGroup.InnerIdentificationCodes
				.Concat(innerGroup.InnerIdentificationCodes)
				.Append(directBottle)
				.Select(x => x.Id)
				.OrderBy(x => x);

			Assert.Equal(expected, ((TrueMarkAnyCode)pallet).GetAllIdentificationCodes().Select(x => x.Id).OrderBy(x => x));
		}

		[Fact]
		public void GetAllIdentificationCodes_IdentificationCode_Itself()
		{
			var bottle = Bottle();

			Assert.Same(bottle, Assert.Single(((TrueMarkAnyCode)bottle).GetAllIdentificationCodes()));
		}

		private static object ToEntity(TrueMarkAnyCode code) =>
			code.Match<object>(transportCode => transportCode, groupCode => groupCode, identificationCode => identificationCode);

		private TrueMarkTransportCode Pallet(TrueMarkTransportCode parentPallet = null)
		{
			var pallet = new TrueMarkTransportCode { Id = _nextId++, RawCode = $"pallet-{_nextId}" };
			parentPallet?.AddInnerTransportCode(pallet);
			return pallet;
		}

		private TrueMarkGroupCode Group(TrueMarkTransportCode pallet = null, TrueMarkGroupCode parentGroup = null, int bottlesCount = 2)
		{
			var group = new TrueMarkGroupCode { Id = _nextId++, GTIN = "group-gtin", SerialNumber = $"group-{_nextId}", RawCode = $"group-raw-{_nextId}" };
			pallet?.AddInnerGroupCode(group);
			parentGroup?.AddInnerGroupCode(group);

			for(var i = 0; i < bottlesCount; i++)
			{
				group.AddInnerIdentificationCode(Bottle());
			}

			return group;
		}

		private TrueMarkIdentificationCode Bottle() =>
			new TrueMarkIdentificationCode { Id = _nextId++, Gtin = "bottle-gtin", SerialNumber = $"bottle-{_nextId}", RawCode = $"bottle-raw-{_nextId}" };
	}
}
