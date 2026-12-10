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
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class CodesUsageInOtherOrdersTests
	{
		private const int _ownOrderId = 10;
		private const int _otherOrderId = 20;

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
						_resultCodeUsages.Where(x => ids.Contains(x.Code.Id)).ToList());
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

			var codeUsages = await GetCodeUsagesAsync(bottles.Take(2));
			var aggregateCodes = await GetAggregateCodesAsync(bottles.Take(2));

			Assert.Empty(codeUsages);
			Assert.Equal(new object[] { group, pallet }, aggregateCodes.Select(x => ToEntity(x.Code)));
			Assert.Equal(
				$"бутылка {bottles[2].IdentificationCode} использована в заказе {_otherOrderId}",
				aggregateCodes[0].Usage.ToReason());
			Assert.Single(aggregateCodes, x => x.Kind == TrueMarkAggregateCodeKind.Group);
		}

		[Fact]
		public async Task R10_2_TaskBottleInOtherOrder_InCodeUsages_WithProblemMessage()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[0], _otherOrderId);

			var codeUsages = await GetCodeUsagesAsync(bottles);
			var aggregateCodes = await GetAggregateCodesAsync(bottles);

			var usage = Assert.Single(codeUsages).Value;
			Assert.Same(bottles[0], usage.Code);
			Assert.Equal($"Код {bottles[0].IdentificationCode} уже использован в заказе {_otherOrderId}", ProblemMessage(usage));
			Assert.Single(aggregateCodes, x => x.Kind == TrueMarkAggregateCodeKind.Group);
		}

		[Fact]
		public async Task R10_8_OwnOrderRows_DoNotOccupy()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[0], _ownOrderId);
			UseAsResultCode(bottles[1], _ownOrderId);

			Assert.Empty(await GetCodeUsagesAsync(bottles));
			Assert.Empty(await GetAggregateCodesAsync(bottles));
		}

		[Fact]
		public async Task R10_18_OrderNotDefined_Occupies_WithProductCodeIdInTexts()
		{
			var group = Group();
			var bottles = group.InnerIdentificationCodes.ToArray();
			UseAsResultCode(bottles[0], orderId: null, productCodeId: 9001);

			var codeUsages = await GetCodeUsagesAsync(bottles);
			var aggregateCodes = await GetAggregateCodesAsync(bottles);

			var usage = Assert.Single(codeUsages).Value;
			Assert.Equal($"Код {bottles[0].IdentificationCode} уже использован: заказ не определён, строка кода 9001", ProblemMessage(usage));
			Assert.Equal($"бутылка {bottles[0].IdentificationCode}: заказ не определён, строка кода 9001", usage.ToReason());
			Assert.Single(aggregateCodes, x => x.Kind == TrueMarkAggregateCodeKind.Group);
		}

		[Fact]
		public async Task CodesWithoutAggregates_OnlyCodesChecked()
		{
			var bottle = Bottle();
			UseAsResultCode(bottle, _otherOrderId);

			Assert.Single(await GetCodeUsagesAsync(new[] { bottle }));
			Assert.Empty(await GetAggregateCodesAsync(new[] { bottle }));
		}

		[Fact]
		public async Task NoCodes_EmptyResult()
		{
			Assert.Empty(await GetCodeUsagesAsync(Array.Empty<TrueMarkIdentificationCode>()));
			Assert.Empty(await GetAggregateCodesAsync(Array.Empty<TrueMarkIdentificationCode>()));
		}

		[Fact]
		public async Task R10_5_BottleOfOtherOrderInGroup_PalletAndGroupBusy_NeighbourGroupNot()
		{
			var pallet = Pallet();
			var busyGroup = Group(pallet);
			var neighbourGroup = Group(pallet);
			var busyBottle = busyGroup.InnerIdentificationCodes.First();
			var taskBottles = busyGroup.InnerIdentificationCodes.Concat(neighbourGroup.InnerIdentificationCodes).ToArray();
			UseAsResultCode(busyBottle, _otherOrderId);

			var aggregateCodes = await GetAggregateCodesAsync(taskBottles);

			Assert.Equal(new object[] { busyGroup, pallet }, aggregateCodes.Select(x => ToEntity(x.Code)));
			Assert.All(aggregateCodes, x => Assert.Same(busyBottle, x.Usage.Code));
		}

		[Fact]
		public async Task R10_14_BottleOfOtherOrderDirectlyInPallet_PalletBusy_GroupNot()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			var busyBottle = Bottle();
			pallet.AddInnerIdentificationCode(busyBottle);
			UseAsResultCode(busyBottle, _otherOrderId);

			var aggregateCodes = await GetAggregateCodesAsync(group.InnerIdentificationCodes);

			var busyPallet = Assert.Single(aggregateCodes);
			Assert.Same(pallet, busyPallet.Code.TrueMarkTransportCode);
			Assert.Equal(TrueMarkAggregateCodeKind.Transport, busyPallet.Kind);
			Assert.Equal(pallet.RawCode, busyPallet.DisplayCode);
		}

		private Task<IReadOnlyDictionary<int, TrueMarkResultCodeUsageNode>> GetCodeUsagesAsync(IEnumerable<TrueMarkIdentificationCode> codes) =>
			_service.GetCodesUsageInOtherOrdersAsync(codes, _ownOrderId, CancellationToken.None);

		private Task<IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder>> GetAggregateCodesAsync(
			IEnumerable<TrueMarkIdentificationCode> codes) =>
			_service.GetAggregateCodesWithBottlesInOtherOrdersAsync(_uow, codes, _ownOrderId, CancellationToken.None);

		private static string ProblemMessage(TrueMarkResultCodeUsageNode usage) =>
			TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsedInOrder(usage.Code.IdentificationCode, usage.OrderId, usage.ProductCodeId).Message;

		private void UseAsResultCode(TrueMarkIdentificationCode code, int? orderId, int? productCodeId = null) =>
			_resultCodeUsages.Add(new TrueMarkResultCodeUsageNode
			{
				Code = code,
				ProductCodeId = productCodeId ?? 1000 + code.Id,
				OrderId = orderId
			});

		private static object ToEntity(TrueMarkAnyCode code) =>
			code.Match<object>(transportCode => transportCode, groupCode => groupCode, identificationCode => identificationCode);

		private TrueMarkTransportCode Pallet()
		{
			var pallet = new TrueMarkTransportCode { Id = _nextId++, RawCode = $"pallet-{_nextId}" };
			_transportRepository.Data.Add(pallet);
			return pallet;
		}

		private TrueMarkGroupCode Group(TrueMarkTransportCode pallet = null, int bottlesCount = 2)
		{
			var group = new TrueMarkGroupCode { Id = _nextId++, GTIN = "group-gtin", SerialNumber = $"group-{_nextId}", RawCode = $"group-raw-{_nextId}" };
			_groupRepository.Data.Add(group);
			pallet?.AddInnerGroupCode(group);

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
