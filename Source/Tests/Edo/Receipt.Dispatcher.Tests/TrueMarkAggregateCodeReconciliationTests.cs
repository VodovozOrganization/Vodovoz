using Edo.Common;
using Edo.Common.Aggregation;
using System.Collections.Generic;
using System.Linq;
using TrueMark.Contracts;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class TrueMarkAggregateCodeReconciliationTests
	{
		private const string _sellerInn = "7700000001";
		private const string _otherOurInn = "7700000002";
		private const string _foreignInn = "5000000000";

		private readonly Dictionary<string, ProductInstanceStatus> _aggregateCodeStatuses = new Dictionary<string, ProductInstanceStatus>();
		private readonly Dictionary<string, EdoTaskItemTrueMarkStatus> _itemsStatuses = new Dictionary<string, EdoTaskItemTrueMarkStatus>();
		private int _nextId = 1;

		[Theory]
		[InlineData(ProductInstanceStatusEnum.Disaggregated)]
		[InlineData(ProductInstanceStatusEnum.Disaggregation)]
		[InlineData(ProductInstanceStatusEnum.Retired)]
		[InlineData(ProductInstanceStatusEnum.Withdrawn)]
		[InlineData(ProductInstanceStatusEnum.WrittenOff)]
		public void R1_1_ConfirmedUnfitStatus_Unfit(ProductInstanceStatusEnum status)
		{
			var group = Group(2);
			Answer(group, status, group.InnerIdentificationCodes.Select(x => x.IdentificationCode));

			var result = Classify(group);

			Assert.True(result.IsUnfit);
			Assert.Equal($"в ЧЗ статус {status}", Assert.Single(result.Reasons).Reason);
		}

		[Theory]
		[InlineData(null)]
		[InlineData(ProductInstanceStatusEnum.Emitted)]
		[InlineData(ProductInstanceStatusEnum.Applied)]
		public void R1_4b_UnconfirmedStatus_ExcludedIncompleteAnswer(ProductInstanceStatusEnum? status)
		{
			var group = Group(2);
			Answer(group, status, group.InnerIdentificationCodes.Select(x => x.IdentificationCode));

			var result = Classify(group);

			AssertExcluded(result);
		}

		[Fact]
		public void R1_4b_NoAnswerRow_ExcludedIncompleteAnswer()
		{
			var group = Group(2);

			var result = Classify(group);

			AssertExcluded(result, "в ЧЗ нет данных");
		}

		[Fact]
		public void R1_4b_EmptyComposition_ExcludedIncompleteAnswer()
		{
			var group = Group(2);
			Answer(group, ProductInstanceStatusEnum.Introduced, Enumerable.Empty<string>());

			var result = Classify(group);

			AssertExcluded(result);
		}

		[Fact]
		public void R1_4b_EmptyOwner_ExcludedIncompleteAnswer()
		{
			var group = Group(2);
			Answer(group, ProductInstanceStatusEnum.Introduced, group.InnerIdentificationCodes.Select(x => x.IdentificationCode), ownerInn: "");

			var result = Classify(group);

			AssertExcluded(result);
		}

		[Fact]
		public void R1_4b_ForeignOwner_ExcludedForeignOwner()
		{
			var group = Group(2);
			Answer(group, ProductInstanceStatusEnum.Introduced, group.InnerIdentificationCodes.Select(x => x.IdentificationCode), _foreignInn);

			var result = Classify(group);

			AssertExcluded(result, "в ЧЗ принадлежит другой организации");
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void OtherOurOrganization_SameComposition_Fit(bool isPallet)
		{
			var aggregateCode = AggregateCode(isPallet);
			Answer(aggregateCode, ProductInstanceStatusEnum.Introduced, InnerCodes(aggregateCode), _otherOurInn);

			var result = Classify(aggregateCode);

			Assert.False(result.IsUnfit);
			Assert.False(result.IsExcludedFromDocument);
			Assert.Empty(result.ChildrenToUnlink);
			Assert.Empty(result.Reasons);
		}

		[Fact]
		public void OtherOurOrganization_ExtraCodeInComposition_ExcludedCompositionMismatch()
		{
			var group = Group(2);
			Answer(
				group,
				ProductInstanceStatusEnum.Introduced,
				InnerCodes(group).Concat(new[] { "unknown-bottle" }),
				_otherOurInn);

			var result = Classify(group);

			AssertExcluded(result, "в ЧЗ в составе есть код unknown-bottle, которого нет в нашей базе");
		}

		[Fact]
		public void OtherOurOrganization_Disaggregated_Unfit()
		{
			var group = Group(2);
			Answer(group, ProductInstanceStatusEnum.Disaggregated, InnerCodes(group), _otherOurInn);

			var result = Classify(group);

			Assert.True(result.IsUnfit);
		}

		[Fact]
		public void OtherOurOrganization_UnconfirmedStatus_Excluded()
		{
			var group = Group(2);
			Answer(group, ProductInstanceStatusEnum.Emitted, InnerCodes(group), _otherOurInn);

			var result = Classify(group);

			AssertExcluded(result);
		}

		[Fact]
		public void OtherOurOrganization_BottleOutside_ChildrenToUnlink()
		{
			var group = Group(2);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, new[] { bottles[0].IdentificationCode }, _otherOurInn);
			Known(bottles[1], parentId: null);

			var result = Classify(group);

			Assert.False(result.IsUnfit);
			Assert.Same(bottles[1], Assert.Single(result.ChildrenToUnlink).TrueMarkIdentificationCode);
		}

		[Fact]
		public void R1_2_PartialCompositionWithProofByParent_ChildrenToUnlink()
		{
			var group = Group(3);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, bottles.Take(2).Select(x => x.IdentificationCode));
			Known(bottles[2], parentId: "other-group");

			var result = Classify(group);

			Assert.False(result.IsUnfit);
			Assert.False(result.IsExcludedFromDocument);
			Assert.Same(bottles[2], Assert.Single(result.ChildrenToUnlink).TrueMarkIdentificationCode);
			Assert.Equal($"в ЧЗ код {bottles[2].IdentificationCode} числится вне упаковки", Assert.Single(result.Reasons).Reason);
		}

		[Fact]
		public void OurCodeWithoutStatusAndNotInComposition_ExcludedIncompleteAnswer()
		{
			var group = Group(3);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, bottles.Take(2).Select(x => x.IdentificationCode));

			var result = Classify(group);

			AssertExcluded(result);
		}

		[Fact]
		public void OurCodeWithStatusPointingToAggregateButNotInComposition_ExcludedIncompleteAnswer()
		{
			var group = Group(3);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, bottles.Take(2).Select(x => x.IdentificationCode));
			Known(bottles[2], parentId: group.IdentificationCode);

			var result = Classify(group);

			AssertExcluded(result);
		}

		[Fact]
		public void ExtraCodeInComposition_ExcludedCompositionMismatch()
		{
			var group = Group(2);
			Answer(
				group,
				ProductInstanceStatusEnum.Introduced,
				group.InnerIdentificationCodes.Select(x => x.IdentificationCode).Concat(new[] { "unknown-bottle" }));

			var result = Classify(group);

			AssertExcluded(result, "в ЧЗ в составе есть код unknown-bottle, которого нет в нашей базе");
		}

		[Fact]
		public void R2_3_NoneOfOurCodesInComposition_Unfit()
		{
			var group = Group(2);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, new[] { "foreign-1", "foreign-2" });
			Known(bottles[0], parentId: "foreign-group");
			Known(bottles[1], parentId: null);

			var result = Classify(group);

			Assert.True(result.IsUnfit);
			Assert.Contains(result.Reasons, x => x.Reason == "в ЧЗ в ней нет ни одного нашего кода");
		}

		[Fact]
		public void FullMatchOnSeller_Fit()
		{
			var group = Group(2);
			Answer(group, ProductInstanceStatusEnum.Introduced, group.InnerIdentificationCodes.Select(x => x.IdentificationCode));

			var result = Classify(group);

			Assert.False(result.IsUnfit);
			Assert.False(result.IsExcludedFromDocument);
			Assert.Empty(result.ChildrenToUnlink);
			Assert.Empty(result.Reasons);
		}

		[Fact]
		public void R1_3_PalletWithGroupOutsideByGroupAnswer_ChildrenToUnlink()
		{
			var pallet = Pallet();
			var keptGroup = Group(2);
			var movedGroup = Group(2);
			pallet.AddInnerGroupCode(keptGroup);
			pallet.AddInnerGroupCode(movedGroup);
			Answer(pallet, ProductInstanceStatusEnum.Introduced, new[] { keptGroup.IdentificationCode });
			Answer(
				movedGroup,
				ProductInstanceStatusEnum.Introduced,
				movedGroup.InnerIdentificationCodes.Select(x => x.IdentificationCode),
				parentId: "other-pallet");

			var result = Classify(pallet);

			Assert.False(result.IsUnfit);
			Assert.Same(movedGroup, Assert.Single(result.ChildrenToUnlink).TrueMarkGroupCode);
			Assert.Equal($"в ЧЗ код {movedGroup.IdentificationCode} числится вне паллеты", Assert.Single(result.Reasons).Reason);
		}

		[Fact]
		public void R1_4d_PalletWithoutComposition_ExcludedIncompleteAnswer()
		{
			var pallet = Pallet();
			pallet.AddInnerGroupCode(Group(2));
			Answer(pallet, ProductInstanceStatusEnum.Introduced, Enumerable.Empty<string>());

			var result = Classify(pallet);

			AssertExcluded(result, "в ЧЗ нет состава паллеты");
		}

		[Fact]
		public void OurCodeWithItemStatusWithoutAnswerAndNotInComposition_NotProof()
		{
			var group = Group(3);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, bottles.Take(2).Select(x => x.IdentificationCode));
			_itemsStatuses[bottles[2].IdentificationCode] = new EdoTaskItemTrueMarkStatus();

			var result = Classify(group);

			AssertExcluded(result, $"в ЧЗ нет данных о вложенном коде {bottles[2].IdentificationCode}");
		}

		private TrueMarkAggregateCodeReconciliation Classify(TrueMarkAnyCode aggregateCode) =>
			TrueMarkAggregateCodeReconciliation.Create(
				aggregateCode,
				_aggregateCodeStatuses,
				_itemsStatuses,
				new[] { _sellerInn, _otherOurInn });

		private static void AssertExcluded(TrueMarkAggregateCodeReconciliation result, string expectedReason = null)
		{
			Assert.False(result.IsUnfit);
			Assert.True(result.IsExcludedFromDocument);
			Assert.Empty(result.ChildrenToUnlink);

			if(expectedReason is null)
			{
				Assert.NotEmpty(result.Reasons);
			}
			else
			{
				Assert.Equal(expectedReason, Assert.Single(result.Reasons).Reason);
			}
		}

		private void Answer(
			TrueMarkAnyCode code,
			ProductInstanceStatusEnum? status,
			IEnumerable<string> childs,
			string ownerInn = _sellerInn,
			string parentId = null)
		{
			var key = TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(code);

			_aggregateCodeStatuses[key] = new ProductInstanceStatus
			{
				IdentificationCode = key,
				Status = status,
				Childs = childs.ToList(),
				OwnerInn = ownerInn,
				ParentId = parentId
			};
		}

		private void Known(TrueMarkIdentificationCode bottle, string parentId) =>
			_itemsStatuses[bottle.IdentificationCode] = new EdoTaskItemTrueMarkStatus
			{
				ProductInstanceStatus = new ProductInstanceStatus
				{
					IdentificationCode = bottle.IdentificationCode,
					Status = ProductInstanceStatusEnum.Introduced,
					ParentId = parentId,
					OwnerInn = _sellerInn
				}
			};

		private TrueMarkGroupCode Group(int bottlesCount)
		{
			var group = new TrueMarkGroupCode { Id = _nextId++, GTIN = "group-gtin", SerialNumber = "group-" + _nextId };

			for(var i = 0; i < bottlesCount; i++)
			{
				group.AddInnerIdentificationCode(new TrueMarkIdentificationCode
				{
					Id = _nextId++,
					Gtin = "unit-gtin",
					SerialNumber = "bottle-" + _nextId
				});
			}

			return group;
		}

		private TrueMarkAnyCode AggregateCode(bool isPallet)
		{
			if(!isPallet)
			{
				return Group(2);
			}

			var pallet = Pallet();
			pallet.AddInnerGroupCode(Group(2));
			return pallet;
		}

		private static IEnumerable<string> InnerCodes(TrueMarkAnyCode aggregateCode) =>
			aggregateCode.GetInnerCodes().Select(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode);

		private TrueMarkTransportCode Pallet() =>
			new TrueMarkTransportCode { Id = _nextId++, RawCode = "pallet-" + _nextId };
	}
}
