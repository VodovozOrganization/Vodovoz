using Edo.Common.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using QS.DomainModel.UoW;
using Receipt.Dispatcher.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class DeleteDocumentAggregateCodesTests
	{
		private const int _edoTaskId = 77;

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly List<object> _deleted = new List<object>();
		private readonly GenericRepositoryFixture<TrueMarkGroupCode> _groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
		private readonly GenericRepositoryFixture<TrueMarkTransportCode> _transportRepository =
			new GenericRepositoryFixture<TrueMarkTransportCode>();
		private readonly GenericRepositoryFixture<UpdProductCode> _updCodeRepository = new GenericRepositoryFixture<UpdProductCode>();
		private readonly GenericRepositoryFixture<EdoUpdInventPositionCode> _oldUpdCodeRepository =
			new GenericRepositoryFixture<EdoUpdInventPositionCode>();
		private readonly TrueMarkCodeHierarchyService _service;
		private int _nextId = 1;

		public DeleteDocumentAggregateCodesTests()
		{
			_uow.When(x => x.DeleteAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()))
				.Do(call => _deleted.Add(call[0]));

			_service = new TrueMarkCodeHierarchyService(
				Substitute.For<ILogger<TrueMarkCodeHierarchyService>>(),
				_uow,
				_groupRepository,
				_transportRepository,
				_oldUpdCodeRepository,
				_updCodeRepository,
				new GenericRepositoryFixture<FiscalInventPosition>(),
				new GenericRepositoryFixture<TransferOrderTrueMarkCode>(),
				Substitute.For<ITrueMarkCodeRepository>(),
				Substitute.For<ITrueMarkApiClient>(),
				Substitute.For<IEdoRepository>());
		}

		[Fact]
		public async Task R3_12_GroupInDocument_DeletesGroupAndPallet_NeighbourGroupKeepsBottles()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var neighbourGroup = Group(pallet);
			var directBottle = Bottle();
			pallet.AddInnerIdentificationCode(directBottle);
			var groupBottles = group.InnerIdentificationCodes.ToArray();
			var neighbourBottles = neighbourGroup.InnerIdentificationCodes.ToArray();
			var otherOrderUpdCode = new UpdProductCode { GroupCode = neighbourGroup, IdentificationCode = neighbourGroup.IdentificationCode };
			_updCodeRepository.Data.Add(otherOrderUpdCode);

			await DeleteAsync(groups: new[] { group });

			Assert.Equal(new object[] { group, pallet }, _deleted);
			Assert.Empty(group.InnerIdentificationCodes);
			Assert.All(groupBottles, x => Assert.Null(x.ParentGroupCodeId));
			Assert.Null(neighbourGroup.ParentTransportCodeId);
			Assert.Equal(neighbourBottles, neighbourGroup.InnerIdentificationCodes);
			Assert.All(neighbourBottles, x => Assert.Equal(neighbourGroup.Id, x.ParentGroupCodeId));
			Assert.Null(directBottle.ParentTransportCodeId);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.Empty(pallet.InnerIdentificationCodes);
			Assert.Same(neighbourGroup, otherOrderUpdCode.GroupCode);
		}

		[Fact]
		public async Task R3_13_BottleReplacedFromPool_SourceBottleGroupNotTouched()
		{
			var pallet = Pallet();
			var sourceBottleGroup = Group(pallet);
			var poolBottle = Bottle();

			await DeleteAsync(bottles: new[] { poolBottle });

			Assert.Empty(_deleted);
			Assert.Equal(pallet.Id, sourceBottleGroup.ParentTransportCodeId);
			Assert.Contains(sourceBottleGroup, pallet.InnerGroupCodes);
			Assert.All(sourceBottleGroup.InnerIdentificationCodes, x => Assert.Equal(sourceBottleGroup.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task R3_14_BottlesDirectlyInPallet_DeletesPalletAndReleasesAllBottles()
		{
			var pallet = Pallet();
			var bottles = Enumerable.Range(0, 4).Select(_ => Bottle()).ToArray();

			foreach(var bottle in bottles)
			{
				pallet.AddInnerIdentificationCode(bottle);
			}

			await DeleteAsync(bottles: bottles.Take(2));

			Assert.Equal(new object[] { pallet }, _deleted);
			Assert.All(bottles, x => Assert.Null(x.ParentTransportCodeId));
			Assert.Empty(pallet.InnerIdentificationCodes);
		}

		[Fact]
		public async Task BottleStillLinkedToGroup_DeletesItsGroupAndPallet()
		{
			var pallet = Pallet();
			var group = Group(pallet, bottlesCount: 3);
			var neighbourGroup = Group(pallet);
			var groupBottles = group.InnerIdentificationCodes.ToArray();

			await DeleteAsync(bottles: new[] { groupBottles[0] });

			Assert.Equal(new object[] { group, pallet }, _deleted);
			Assert.All(groupBottles, x => Assert.Null(x.ParentGroupCodeId));
			Assert.Null(neighbourGroup.ParentTransportCodeId);
			Assert.All(neighbourGroup.InnerIdentificationCodes, x => Assert.Equal(neighbourGroup.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task SameGroupFromGroupAndBottle_DeletedOnce()
		{
			var pallet = Pallet();
			var group = Group(pallet);

			await DeleteAsync(groups: new[] { group, group }, bottles: group.InnerIdentificationCodes.ToArray());

			Assert.Equal(new object[] { group, pallet }, _deleted);
		}

		[Fact]
		public async Task R5_3_GroupReferencesInDocumentsCleared_CodeTextKept()
		{
			var group = Group();
			var updCode = new UpdProductCode { GroupCode = group, IdentificationCode = "group-code-text" };
			var oldUpdCode = new EdoUpdInventPositionCode { GroupCode = group };
			_updCodeRepository.Data.Add(updCode);
			_oldUpdCodeRepository.Data.Add(oldUpdCode);

			await DeleteAsync(groups: new[] { group });

			Assert.Equal(new object[] { group }, _deleted);
			Assert.Null(updCode.GroupCode);
			Assert.Equal("group-code-text", updCode.IdentificationCode);
			Assert.Null(oldUpdCode.GroupCode);
		}

		[Fact]
		public async Task NoCodesInDocument_DeletesNothing()
		{
			var pallet = Pallet();
			Group(pallet);

			await DeleteAsync();

			Assert.Empty(_deleted);
		}

		[Fact]
		public async Task UnlinkAggregateCodes_GroupAndPalletReleased_NeighbourGroupKeepsBottles_NothingDeleted()
		{
			var pallet = Pallet();
			var group = Group(pallet, bottlesCount: 3);
			var neighbourGroup = Group(pallet);
			var groupBottles = group.InnerIdentificationCodes.ToArray();
			var neighbourBottles = neighbourGroup.InnerIdentificationCodes.ToArray();

			await UnlinkAsync(null, groupBottles[0], groupBottles[1]);

			Assert.Empty(_deleted);
			Assert.All(groupBottles, x => Assert.Null(x.ParentGroupCodeId));
			Assert.Empty(group.InnerIdentificationCodes);
			Assert.Null(group.ParentTransportCodeId);
			Assert.Null(neighbourGroup.ParentTransportCodeId);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.Equal(neighbourBottles, neighbourGroup.InnerIdentificationCodes);
			Assert.All(neighbourBottles, x => Assert.Equal(neighbourGroup.Id, x.ParentGroupCodeId));
			await _uow.Received(1).SaveAsync(
				Arg.Is<TrueMarkGroupCode>(x => x.Id == group.Id),
				cancellationToken: Arg.Any<CancellationToken>());
			await _uow.Received(1).SaveAsync(
				Arg.Is<TrueMarkGroupCode>(x => x.Id == neighbourGroup.Id),
				cancellationToken: Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task UnlinkAggregateCodes_BottlesDirectlyInPallet_AllBottlesReleased()
		{
			var pallet = Pallet();
			var bottles = Enumerable.Range(0, 4).Select(_ => Bottle()).ToArray();

			foreach(var bottle in bottles)
			{
				pallet.AddInnerIdentificationCode(bottle);
			}

			await UnlinkAsync(bottles[0]);

			Assert.Empty(_deleted);
			Assert.Empty(pallet.InnerIdentificationCodes);
			Assert.All(bottles, x => Assert.Null(x.ParentTransportCodeId));
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_BottleInGroupOnPallet_GroupAndPalletUnlinked_NeighbourKept()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var neighbourGroup = Group(pallet);
			var groupBottles = group.InnerIdentificationCodes.ToArray();
			var neighbourBottles = neighbourGroup.InnerIdentificationCodes.ToArray();

			await UnlinkParentsAsync(bottles: new[] { groupBottles[0] });

			Assert.Empty(_deleted);
			Assert.Empty(group.InnerIdentificationCodes);
			Assert.All(groupBottles, x => Assert.Null(x.ParentGroupCodeId));
			Assert.Null(group.ParentTransportCodeId);
			Assert.Null(neighbourGroup.ParentTransportCodeId);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.Equal(neighbourBottles, neighbourGroup.InnerIdentificationCodes);
			Assert.All(neighbourBottles, x => Assert.Equal(neighbourGroup.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_BottleInGroupWithoutPallet_GroupUnlinked()
		{
			var group = Group();
			var groupBottles = group.InnerIdentificationCodes.ToArray();

			await UnlinkParentsAsync(bottles: new[] { groupBottles[1] });

			Assert.Empty(_deleted);
			Assert.Empty(group.InnerIdentificationCodes);
			Assert.All(groupBottles, x => Assert.Null(x.ParentGroupCodeId));
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_BottleOnPallet_PalletUnlinked_GroupKept()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var groupBottles = group.InnerIdentificationCodes.ToArray();
			var palletBottles = Enumerable.Range(0, 2).Select(_ => Bottle()).ToArray();

			foreach(var bottle in palletBottles)
			{
				pallet.AddInnerIdentificationCode(bottle);
			}

			await UnlinkParentsAsync(bottles: new[] { palletBottles[0] });

			Assert.Empty(_deleted);
			Assert.All(palletBottles, x => Assert.Null(x.ParentTransportCodeId));
			Assert.Empty(pallet.InnerIdentificationCodes);
			Assert.Null(group.ParentTransportCodeId);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.Equal(groupBottles, group.InnerIdentificationCodes);
			Assert.All(groupBottles, x => Assert.Equal(group.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_WholeGroupOnPallet_OnlyPalletUnlinked()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var neighbourGroup = Group(pallet);
			var groupBottles = group.InnerIdentificationCodes.ToArray();
			var neighbourBottles = neighbourGroup.InnerIdentificationCodes.ToArray();

			await UnlinkParentsAsync(groups: new[] { group });

			Assert.Empty(_deleted);
			Assert.Null(group.ParentTransportCodeId);
			Assert.Null(neighbourGroup.ParentTransportCodeId);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.Equal(groupBottles, group.InnerIdentificationCodes);
			Assert.All(groupBottles, x => Assert.Equal(group.Id, x.ParentGroupCodeId));
			Assert.Equal(neighbourBottles, neighbourGroup.InnerIdentificationCodes);
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_NoParents_NothingChanged()
		{
			var group = Group();
			var groupBottles = group.InnerIdentificationCodes.ToArray();
			var bottle = Bottle();

			await UnlinkParentsAsync(groups: new[] { group }, bottles: new[] { bottle, null });

			Assert.Empty(_deleted);
			Assert.Equal(groupBottles, group.InnerIdentificationCodes);
			Assert.All(groupBottles, x => Assert.Equal(group.Id, x.ParentGroupCodeId));
			Assert.Empty(_uow.ReceivedCalls());
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_MixedDocument_OnlyParentsUnlinked()
		{
			var pallet = Pallet();
			var wholeGroup = Group(pallet);
			var bottleGroup = Group(pallet);
			var poolGroup = Group(pallet);
			var neighbourGroup = Group(pallet);
			var wholeGroupBottles = wholeGroup.InnerIdentificationCodes.ToArray();
			var neighbourBottles = neighbourGroup.InnerIdentificationCodes.ToArray();
			var bottleGroupBottles = bottleGroup.InnerIdentificationCodes.ToArray();
			var poolGroupBottles = poolGroup.InnerIdentificationCodes.ToArray();

			await UnlinkParentsAsync(
				groups: new[] { wholeGroup },
				bottles: new[] { bottleGroupBottles[0], poolGroupBottles[1] });

			Assert.Empty(_deleted);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.All(new[] { wholeGroup, bottleGroup, poolGroup, neighbourGroup }, x => Assert.Null(x.ParentTransportCodeId));
			Assert.Equal(wholeGroupBottles, wholeGroup.InnerIdentificationCodes);
			Assert.Equal(neighbourBottles, neighbourGroup.InnerIdentificationCodes);
			Assert.Empty(bottleGroup.InnerIdentificationCodes);
			Assert.Empty(poolGroup.InnerIdentificationCodes);
			Assert.All(bottleGroupBottles.Concat(poolGroupBottles), x => Assert.Null(x.ParentGroupCodeId));
		}

		[Fact]
		public async Task UnlinkParentAggregateCodes_Repeated_NothingChanged()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var neighbourGroup = Group(pallet);
			var bottle = group.InnerIdentificationCodes.First();
			await UnlinkParentsAsync(bottles: new[] { bottle });
			_uow.ClearReceivedCalls();

			await UnlinkParentsAsync(bottles: new[] { bottle });

			Assert.Empty(_deleted);
			Assert.Empty(_uow.ReceivedCalls());
			Assert.Null(neighbourGroup.ParentTransportCodeId);
			Assert.All(neighbourGroup.InnerIdentificationCodes, x => Assert.Equal(neighbourGroup.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task RejectTaskProductCodes_CodesRejected_AggregatesNotDeleted()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var bottle = group.InnerIdentificationCodes.First();
			var productCode = new AutoTrueMarkProductCode
			{
				SourceCode = bottle,
				ResultCode = bottle,
				SourceCodeStatus = SourceProductCodeStatus.Accepted
			};
			var task = new ReceiptEdoTask();
			task.Items.Add(new EdoTaskItem { ProductCode = productCode });
			task.Items.Add(new EdoTaskItem());

			await _service.RejectTaskProductCodesAsync(_uow, task, CancellationToken.None);

			Assert.Equal(SourceProductCodeStatus.Rejected, productCode.SourceCodeStatus);
			Assert.Null(productCode.ResultCode);
			Assert.Empty(_deleted);
			Assert.Equal(group.Id, bottle.ParentGroupCodeId);
			Assert.Equal(pallet.Id, group.ParentTransportCodeId);
		}

		private Task UnlinkAsync(params TrueMarkIdentificationCode[] bottles) =>
			_service.UnlinkAggregateCodesAsync(_uow, _edoTaskId, bottles, CancellationToken.None);

		private Task UnlinkParentsAsync(
			IEnumerable<TrueMarkGroupCode> groups = null,
			IEnumerable<TrueMarkIdentificationCode> bottles = null) =>
			_service.UnlinkParentAggregateCodesAsync(
				_uow,
				_edoTaskId,
				groups ?? Array.Empty<TrueMarkGroupCode>(),
				bottles ?? Array.Empty<TrueMarkIdentificationCode>(),
				CancellationToken.None);

		private Task DeleteAsync(
			IEnumerable<TrueMarkGroupCode> groups = null,
			IEnumerable<TrueMarkIdentificationCode> bottles = null) =>
			_service.DeleteDocumentAggregateCodesAsync(
				_uow,
				_edoTaskId,
				groups ?? Array.Empty<TrueMarkGroupCode>(),
				bottles ?? Array.Empty<TrueMarkIdentificationCode>(),
				CancellationToken.None);

		private TrueMarkTransportCode Pallet()
		{
			var pallet = new TrueMarkTransportCode { Id = _nextId++, RawCode = $"pallet-{_nextId}" };
			_transportRepository.Data.Add(pallet);
			return pallet;
		}

		private TrueMarkGroupCode Group(TrueMarkTransportCode pallet = null, int bottlesCount = 2)
		{
			var group = new TrueMarkGroupCode { Id = _nextId++, GTIN = "group-gtin", SerialNumber = $"group-{_nextId}" };
			_groupRepository.Data.Add(group);
			pallet?.AddInnerGroupCode(group);

			for(var i = 0; i < bottlesCount; i++)
			{
				group.AddInnerIdentificationCode(Bottle());
			}

			return group;
		}

		private TrueMarkIdentificationCode Bottle() =>
			new TrueMarkIdentificationCode { Id = _nextId++, Gtin = "bottle-gtin", SerialNumber = $"bottle-{_nextId}" };
	}
}
