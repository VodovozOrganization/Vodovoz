using Edo.Common.Aggregation;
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
using Vodovoz.Core.Domain.Errors;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class CodesUsageInOtherOrdersTests
	{
		private const int _ownOrderId = 10;
		private const int _otherOrderId = 20;
		private const int _transferOrderId = 30;

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository = Substitute.For<ITrueMarkCodeRepository>();
		private readonly List<TrueMarkResultCodeUsageNode> _resultCodeUsages = new List<TrueMarkResultCodeUsageNode>();
		private readonly GenericRepositoryFixture<TrueMarkGroupCode> _groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
		private readonly GenericRepositoryFixture<TrueMarkTransportCode> _transportRepository =
			new GenericRepositoryFixture<TrueMarkTransportCode>();
		private readonly TrueMarkCodeHierarchyService _service;
		private int _nextId = 1;

		public CodesUsageInOtherOrdersTests()
		{
			_trueMarkCodeRepository
				.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var ids = new HashSet<int>((IEnumerable<int>)call[0]);
					return Task.FromResult<IReadOnlyCollection<TrueMarkResultCodeUsageNode>>(
						_resultCodeUsages.Where(x => ids.Contains(x.IdentificationCodeId)).ToList());
				});

			_service = new TrueMarkCodeHierarchyService(
				Substitute.For<ILogger<TrueMarkCodeHierarchyService>>(),
				_uow,
				_groupRepository,
				_transportRepository,
				new GenericRepositoryFixture<EdoUpdInventPositionCode>(),
				new GenericRepositoryFixture<UpdProductCode>(),
				new GenericRepositoryFixture<FiscalInventPosition>(),
				new GenericRepositoryFixture<TransferOrderTrueMarkCode>(),
				_trueMarkCodeRepository,
				Substitute.For<ITrueMarkApiClient>(),
				Substitute.For<IEdoRepository>());
		}

		[Fact]
		public async Task R10_1_BottleOfGroupInOtherOrder_GroupAndPalletBusy_WithReason()
		{
			var pallet = Pallet();
			var group = Group(pallet, bottlesCount: 3);
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[2], _otherOrderId);

			var result = await CheckAsync(bottles.Take(2), bottles.Take(2));

			Assert.Empty(result.CodeUsages);
			Assert.Equal(new object[] { group, pallet }, result.AggregateCodesWithBottlesInOtherOrders.Select(x => ToEntity(x.Code)));
			Assert.Equal(
				$"бутылка {bottles[2].IdentificationCode} использована в заказе {_otherOrderId}",
				result.AggregateCodesWithBottlesInOtherOrders[0].Usage.ToReason());
			Assert.Single(result.GroupCodesWithBottlesInOtherOrders);
		}

		[Fact]
		public async Task R10_2_TaskBottleInOtherOrder_InCodeUsages_WithProblemMessage()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[0], _otherOrderId);

			var result = await CheckAsync(bottles, bottles);

			var usage = Assert.Single(result.CodeUsages).Value;
			Assert.Same(bottles[0], usage.Code);
			Assert.Equal($"Код {bottles[0].IdentificationCode} уже использован в заказе {_otherOrderId}", ProblemMessage(usage));
			Assert.Single(result.GroupCodesWithBottlesInOtherOrders);
		}

		[Fact]
		public async Task R10_8_OwnOrderRows_DoNotOccupy()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[0], _ownOrderId);
			UseAsResultCode(bottles[1], _ownOrderId);

			var result = await CheckAsync(bottles, bottles);

			Assert.Empty(result.CodeUsages);
			Assert.Empty(result.AggregateCodesWithBottlesInOtherOrders);
		}

		[Fact]
		public async Task Q47_TransferParticipantOrders_DoNotOccupy()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[1], _transferOrderId);

			var result = await CheckAsync(bottles.Take(1), bottles.Take(1), _ownOrderId, _transferOrderId);

			Assert.Empty(result.AggregateCodesWithBottlesInOtherOrders);
		}

		[Fact]
		public async Task R10_18_OrderNotDefined_Occupies_WithProductCodeIdInTexts()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[0], orderId: null, productCodeId: 9001);

			var result = await CheckAsync(bottles, bottles);

			var usage = Assert.Single(result.CodeUsages).Value;
			Assert.Equal($"Код {bottles[0].IdentificationCode} уже использован: заказ не определён, строка кода 9001", ProblemMessage(usage));
			Assert.Equal($"бутылка {bottles[0].IdentificationCode}: заказ не определён, строка кода 9001", usage.ToReason());
			Assert.Single(result.GroupCodesWithBottlesInOtherOrders);
		}

		[Fact]
		public async Task CodesWithoutAggregates_OnlyCodesChecked()
		{
			var bottle = Bottle();
			UseAsResultCode(bottle, _otherOrderId);

			var result = await CheckAsync(new[] { bottle }, new[] { bottle });

			Assert.Single(result.CodeUsages);
			Assert.Empty(result.AggregateCodesWithBottlesInOtherOrders);
		}

		[Fact]
		public async Task NoCodes_EmptyResult_RepositoryNotCalled()
		{
			var result = await CheckAsync(Array.Empty<TrueMarkIdentificationCode>(), Array.Empty<TrueMarkIdentificationCode>());

			Assert.Same(TrueMarkCodesUsageInOtherOrders.Empty, result);
			await _trueMarkCodeRepository.DidNotReceive()
				.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>());
		}

		private Task<TrueMarkCodesUsageInOtherOrders> CheckAsync(
			IEnumerable<TrueMarkIdentificationCode> codes,
			IEnumerable<TrueMarkIdentificationCode> aggregatedCodes,
			params int[] ownOrderIds) =>
			_service.GetCodesUsageInOtherOrdersAsync(
				_uow,
				codes,
				aggregatedCodes,
				ownOrderIds.Any() ? ownOrderIds : new[] { _ownOrderId },
				CancellationToken.None);

		[Fact]
		public async Task NestedGroup_BottleOfOtherOrderInInnerGroup_BothGroupsBusy()
		{
			var outerGroup = Group(bottlesCount: 1);
			var innerGroup = Group(parentGroup: outerGroup);
			var taskBottles = new[] { outerGroup.InnerIdentificationCodes.Single(), innerGroup.InnerIdentificationCodes.First() };
			UseAsResultCode(innerGroup.InnerIdentificationCodes.Last(), _otherOrderId);

			var result = await CheckAsync(taskBottles, taskBottles);

			Assert.Equal(new object[] { innerGroup, outerGroup }, result.AggregateCodesWithBottlesInOtherOrders.Select(x => ToEntity(x.Code)));
		}

		[Fact]
		public async Task R10_5_PalletWithNestedPallet_BottleOfOtherOrderInGroup_PalletsAndGroupBusy_NeighbourGroupNot()
		{
			var pallet = Pallet();
			var innerPallet = Pallet(pallet);
			var busyGroup = Group(innerPallet);
			var neighbourGroup = Group(innerPallet);
			var busyBottle = busyGroup.InnerIdentificationCodes.First();
			var taskBottles = busyGroup.InnerIdentificationCodes.Concat(neighbourGroup.InnerIdentificationCodes).ToArray();
			UseAsResultCode(busyBottle, _otherOrderId);

			var result = await CheckAsync(Array.Empty<TrueMarkIdentificationCode>(), taskBottles);

			Assert.Equal(
				new object[] { busyGroup, innerPallet, pallet },
				result.AggregateCodesWithBottlesInOtherOrders.Select(x => ToEntity(x.Code)));
			Assert.All(result.AggregateCodesWithBottlesInOtherOrders, x => Assert.Same(busyBottle, x.Usage.Code));
		}

		[Fact]
		public async Task R10_14_BottleOfOtherOrderDirectlyInPallet_PalletBusy_GroupNot()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var busyBottle = Bottle();
			pallet.AddInnerIdentificationCode(busyBottle);
			UseAsResultCode(busyBottle, _otherOrderId);

			var result = await CheckAsync(Array.Empty<TrueMarkIdentificationCode>(), group.InnerIdentificationCodes.ToArray());

			var busyPallet = Assert.Single(result.AggregateCodesWithBottlesInOtherOrders);
			Assert.Same(pallet, busyPallet.Code.TrueMarkTransportCode);
			Assert.Equal(TrueMarkAggregateCodeKind.Transport, busyPallet.Kind);
			Assert.Equal(pallet.RawCode, busyPallet.DisplayCode);
		}

		[Fact]
		public async Task ThrowIfTaskCodesUsedInOtherOrdersAsync_ManyCodes_MessageFitsLimit()
		{
			var bottles = Enumerable.Range(0, 100).Select(_ => Bottle()).ToArray();

			foreach(var bottle in bottles)
			{
				UseAsResultCode(bottle, _otherOrderId);
			}

			var taskItems = bottles.Select(x => new EdoTaskItem { ProductCode = new AutoTrueMarkProductCode { SourceCode = x } });

			var exception = await Assert.ThrowsAsync<Edo.Common.CodeDuplicatedException>(() =>
				_service.ThrowIfTaskCodesUsedInOtherOrdersAsync(_uow, taskItems, _ownOrderId, CancellationToken.None));

			AssertFitsLimitWithNotShownCount(exception.Message, bottles.Length);
		}

		[Fact]
		public async Task ThrowIfGroupCodesHaveBottlesInOtherOrdersAsync_ManyGroupCodes_MessageFitsLimit()
		{
			var groups = Enumerable.Range(0, 50).Select(_ => Group()).ToArray();

			foreach(var group in groups)
			{
				UseAsResultCode(group.InnerIdentificationCodes.Last(), _otherOrderId);
			}

			var groupCodesWithTaskItems = groups.ToDictionary(
				x => x,
				x => (IEnumerable<EdoTaskItem>)new[]
				{
					new EdoTaskItem { ProductCode = new AutoTrueMarkProductCode { SourceCode = x.InnerIdentificationCodes.First() } }
				});

			var exception = await Assert.ThrowsAsync<Edo.Common.CodeDuplicatedException>(() =>
				_service.ThrowIfGroupCodesHaveBottlesInOtherOrdersAsync(_uow, groupCodesWithTaskItems, _ownOrderId, CancellationToken.None));

			AssertFitsLimitWithNotShownCount(exception.Message, groups.Length);
		}

		private static void AssertFitsLimitWithNotShownCount(string message, int reasonsCount)
		{
			Assert.True(message.Length <= Edo.Common.TrueMarkAggregateCodeConflictException.MaxMessageLength);

			var parts = message.Split("; ");
			Assert.StartsWith($"и ещё {reasonsCount - (parts.Length - 1)} код", parts.Last());
		}

		private static string ProblemMessage(TrueMarkCodeUsageInOtherOrder usage) =>
			TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsedInOrder(usage.Code.IdentificationCode, usage.OrderId, usage.ProductCodeId).Message;

		private void UseAsResultCode(TrueMarkIdentificationCode code, int? orderId, int? productCodeId = null) =>
			_resultCodeUsages.Add(new TrueMarkResultCodeUsageNode
			{
				IdentificationCodeId = code.Id,
				ProductCodeId = productCodeId ?? 1000 + code.Id,
				OrderId = orderId
			});

		private static object ToEntity(TrueMarkAnyCode code) =>
			code.Match<object>(transportCode => transportCode, groupCode => groupCode, identificationCode => identificationCode);

		private TrueMarkTransportCode Pallet(TrueMarkTransportCode parentPallet = null)
		{
			var pallet = new TrueMarkTransportCode { Id = _nextId++, RawCode = $"pallet-{_nextId}" };
			_transportRepository.Data.Add(pallet);
			parentPallet?.AddInnerTransportCode(pallet);
			return pallet;
		}

		private TrueMarkGroupCode Group(TrueMarkTransportCode pallet = null, TrueMarkGroupCode parentGroup = null, int bottlesCount = 2)
		{
			var group = new TrueMarkGroupCode { Id = _nextId++, GTIN = "group-gtin", SerialNumber = $"group-{_nextId}", RawCode = $"group-raw-{_nextId}" };
			_groupRepository.Data.Add(group);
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
