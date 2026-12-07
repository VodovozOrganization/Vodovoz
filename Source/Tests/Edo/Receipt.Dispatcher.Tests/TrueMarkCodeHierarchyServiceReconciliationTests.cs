using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using QS.DomainModel.UoW;
using Receipt.Dispatcher.Tests.Fixtures;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Contracts;
using TrueMark.Contracts.Responses;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.TrueMark;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class TrueMarkCodeHierarchyServiceReconciliationTests
	{
		private const string _sellerInn = "7700000001";
		private const int _edoTaskId = 10;
		private const int _blockingEdoTaskId = 20;
		private const int _orderId = 30;

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly List<object> _deleted = new List<object>();
		private readonly GenericRepositoryFixture<TrueMarkGroupCode> _groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
		private readonly GenericRepositoryFixture<TrueMarkTransportCode> _transportRepository =
			new GenericRepositoryFixture<TrueMarkTransportCode>();
		private readonly ITrueMarkApiClient _trueMarkApiClient = Substitute.For<ITrueMarkApiClient>();
		private readonly ITrueMarkCodeRepository _trueMarkCodeRepository = Substitute.For<ITrueMarkCodeRepository>();
		private readonly Dictionary<string, ProductInstanceStatus> _answers = new Dictionary<string, ProductInstanceStatus>();
		private readonly List<string[]> _requests = new List<string[]>();
		private readonly List<GroupCodeInEdoDocumentNode> _groupCodesInActiveDocuments = new List<GroupCodeInEdoDocumentNode>();
		private readonly TrueMarkCodeHierarchyService _service;
		private int _nextId = 1;

		public TrueMarkCodeHierarchyServiceReconciliationTests()
		{
			_uow.When(x => x.DeleteAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()))
				.Do(call => _deleted.Add(call[0]));

			_trueMarkApiClient
				.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var codes = ((IEnumerable<string>)call[0]).ToArray();
					_requests.Add(codes);

					return new ProductInstancesInfoResponse
					{
						InstanceStatuses = codes.Where(_answers.ContainsKey).Select(x => _answers[x]).ToList()
					};
				});

			_trueMarkCodeRepository
				.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var ids = ((IEnumerable<int>)call[0]).ToArray();
					return (IReadOnlyCollection<GroupCodeInEdoDocumentNode>)_groupCodesInActiveDocuments
						.Where(x => ids.Contains(x.GroupCodeId))
						.ToList();
				});

			var edoRepository = Substitute.For<IEdoRepository>();
			edoRepository.GetEdoOrganizationsAsync(Arg.Any<CancellationToken>())
				.Returns(new[] { new OrganizationEntity { INN = _sellerInn } });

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
				_trueMarkApiClient,
				edoRepository);
		}

		[Fact]
		public async Task R2_1_UnfitGroupDeleted_NeighboursKept()
		{
			var pallet = Pallet();
			var unfitGroup = Group(pallet);
			var neighbourGroup = Group(pallet);
			var unfitBottles = unfitGroup.InnerIdentificationCodes.ToArray();
			Answer(unfitGroup, ProductInstanceStatusEnum.Disaggregation);
			FitAnswer(neighbourGroup);
			FitAnswer(pallet);

			var result = await ReconcileAndApplyAsync(unfitGroup, neighbourGroup, pallet);

			Assert.Equal(new object[] { unfitGroup }, _deleted);
			Assert.All(unfitBottles, x => Assert.Null(x.ParentGroupCodeId));
			Assert.Null(unfitGroup.ParentTransportCodeId);
			Assert.Equal(new[] { neighbourGroup }, pallet.InnerGroupCodes);
			Assert.All(neighbourGroup.InnerIdentificationCodes, x => Assert.Equal(neighbourGroup.Id, x.ParentGroupCodeId));
			Assert.Empty(result.ExcludedGroupCodeIds);
			Assert.Empty(result.RootTransportCodeIdsToDetach);
		}

		[Fact]
		public async Task R1_1_UnfitRootPalletDeleted_GroupsKept()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			FitAnswer(group);
			Answer(pallet, ProductInstanceStatusEnum.Disaggregated, new[] { group.IdentificationCode });

			var result = await ReconcileAndApplyAsync(group, pallet);

			Assert.Equal(new object[] { pallet }, _deleted);
			Assert.Null(group.ParentTransportCodeId);
			Assert.Empty(pallet.InnerGroupCodes);
			Assert.All(group.InnerIdentificationCodes, x => Assert.Equal(group.Id, x.ParentGroupCodeId));
			Assert.Empty(result.ExcludedGroupCodeIds);
			Assert.Empty(result.RootTransportCodeIdsToDetach);
		}

		[Fact]
		public async Task UnfitGroupAlreadyUnlinked_DeletedWithoutError()
		{
			var group = Group();
			group.ClearAllCodes();
			Answer(group, ProductInstanceStatusEnum.Disaggregation);

			await ReconcileAndApplyAsync(group);

			Assert.Equal(new object[] { group }, _deleted);
		}

		[Fact]
		public async Task R5_UnfitGroupInActiveDocumentOfAnotherTask_ExcludedNotDeleted()
		{
			var group = Group();
			Answer(group, ProductInstanceStatusEnum.Disaggregation);
			_groupCodesInActiveDocuments.Add(new GroupCodeInEdoDocumentNode { GroupCodeId = group.Id, EdoTaskId = _blockingEdoTaskId });

			var result = await ReconcileAndApplyAsync(group);

			Assert.Empty(_deleted);
			Assert.Equal(new[] { group.Id }, result.ExcludedGroupCodeIds);
			Assert.All(group.InnerIdentificationCodes, x => Assert.Equal(group.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task R1_2_ChildrenToUnlink_OnlyProvenChildrenUnlinked()
		{
			var group = Group(bottlesCount: 3);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, bottles.Take(2).Select(x => x.IdentificationCode));
			var itemsStatuses = new Dictionary<string, EdoTaskItemTrueMarkStatus>
			{
				[bottles[2].IdentificationCode] = ItemStatus(bottles[2], parentId: "other-group")
			};

			var result = await ReconcileAndApplyAsync(itemsStatuses, group);

			Assert.Empty(_deleted);
			Assert.Null(bottles[2].ParentGroupCodeId);
			Assert.Equal(bottles.Take(2), group.InnerIdentificationCodes);
			Assert.All(bottles.Take(2), x => Assert.Equal(group.Id, x.ParentGroupCodeId));
			Assert.Empty(result.ExcludedGroupCodeIds);
		}

		[Fact]
		public async Task R2_3_GroupWithoutOurBottlesInComposition_Deleted()
		{
			var group = Group(bottlesCount: 2);
			var bottles = group.InnerIdentificationCodes.ToArray();
			Answer(group, ProductInstanceStatusEnum.Introduced, new[] { "foreign-1", "foreign-2" });
			var itemsStatuses = bottles.ToDictionary(x => x.IdentificationCode, x => ItemStatus(x, parentId: null));

			await ReconcileAndApplyAsync(itemsStatuses, group);

			Assert.Equal(new object[] { group }, _deleted);
			Assert.All(bottles, x => Assert.Null(x.ParentGroupCodeId));
		}

		[Fact]
		public async Task R1_4d_PalletWithoutComposition_RootDetached_RecordKept()
		{
			var outerPallet = Pallet();
			var innerPallet = Pallet(outerPallet);
			var group = Group(innerPallet);
			FitAnswer(group);
			Answer(innerPallet, ProductInstanceStatusEnum.Introduced, Enumerable.Empty<string>());
			FitAnswer(outerPallet);

			var result = await ReconcileAndApplyAsync(group, innerPallet, outerPallet);

			Assert.Empty(_deleted);
			Assert.Equal(new[] { outerPallet.Id }, result.RootTransportCodeIdsToDetach);
			Assert.Equal(innerPallet.Id, group.ParentTransportCodeId);
			Assert.Equal(outerPallet.Id, innerPallet.ParentTransportCodeId);
			Assert.Empty(result.ExcludedGroupCodeIds);
		}

		[Fact]
		public async Task R1_4b_GroupWithIncompleteAnswer_Excluded_LinksKept()
		{
			var group = Group();
			Answer(group, ProductInstanceStatusEnum.Emitted);

			var result = await ReconcileAndApplyAsync(group);

			Assert.Empty(_deleted);
			Assert.Equal(new[] { group.Id }, result.ExcludedGroupCodeIds);
			Assert.All(group.InnerIdentificationCodes, x => Assert.Equal(group.Id, x.ParentGroupCodeId));
		}

		[Fact]
		public async Task Reconcile_OneRequestForAggregateCodesOnly()
		{
			var pallet = Pallet();
			var group = Group(pallet);
			FitAnswer(group);
			FitAnswer(pallet);

			var result = await _service.ReconcileAggregateCodesAsync(new TrueMarkAnyCode[] { group, pallet }, Known(), _sellerInn, default);

			var request = Assert.Single(_requests);
			Assert.Equal(new[] { group.IdentificationCode, pallet.RawCode }.OrderBy(x => x), request.OrderBy(x => x));
			Assert.All(result, x => Assert.False(x.IsUnfit || x.IsExcludedFromDocument || x.ChildrenToUnlink.Any()));
		}

		[Fact]
		public async Task Reconcile_NoAggregateCodes_NoRequest()
		{
			var result = await _service.ReconcileAggregateCodesAsync(new TrueMarkAnyCode[0], Known(), _sellerInn, default);

			Assert.Empty(_requests);
			Assert.Empty(result);
		}

		[Fact]
		public async Task R1_4_TrueMarkError_EdoExceptionOutside()
		{
			var group = Group();
			_trueMarkApiClient
				.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { ErrorMessage = "404 Not Found", NoCodesFound = true });

			await Assert.ThrowsAsync<EdoException>(
				() => _service.ReconcileAggregateCodesAsync(new TrueMarkAnyCode[] { group }, Known(), _sellerInn, default));
		}

		[Fact]
		public async Task R1_4e_Conflicts_NoChanges_PalletWithIncompleteAnswerOnlyWhenRootInDocument()
		{
			var pallet = Pallet();
			var unfitGroup = Group(pallet);
			var excludedGroup = Group(pallet);
			Answer(unfitGroup, ProductInstanceStatusEnum.Disaggregation);
			Answer(excludedGroup, ProductInstanceStatusEnum.Emitted);
			Answer(pallet, ProductInstanceStatusEnum.Introduced, Enumerable.Empty<string>());

			var result = await _service.ReconcileAggregateCodesAsync(
				new TrueMarkAnyCode[] { unfitGroup, excludedGroup, pallet },
				Known(),
				_sellerInn,
				default);

			var conflictsWithoutRoot = Assert.Throws<TrueMarkAggregateCodeConflictException>(
				() => _service.ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(_uow, result, new int[0]));
			var conflictsWithRoot = Assert.Throws<TrueMarkAggregateCodeConflictException>(
				() => _service.ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(_uow, result, new[] { pallet.Id }));

			Assert.Equal(
				new[] { $"Упаковка {unfitGroup.IdentificationCode}: в ЧЗ статус Disaggregation" },
				conflictsWithoutRoot.Conflicts.Select(x => x.ToString()));
			Assert.Equal(
				new[]
				{
					$"Упаковка {unfitGroup.IdentificationCode}: в ЧЗ статус Disaggregation",
					$"Паллета {pallet.RawCode}: в ЧЗ нет состава паллеты"
				},
				conflictsWithRoot.Conflicts.Select(x => x.ToString()));
			Assert.Empty(_deleted);
			Assert.Equal(new[] { unfitGroup, excludedGroup }, pallet.InnerGroupCodes);
			Assert.DoesNotContain(_uow.ReceivedCalls(), x => x.GetMethodInfo().Name == nameof(IUnitOfWork.SaveAsync));
		}

		private Task<TrueMarkAggregateCodesReconciliationApplyResult> ReconcileAndApplyAsync(params TrueMarkAnyCode[] aggregateCodes) =>
			ReconcileAndApplyAsync(Known(), aggregateCodes);

		private async Task<TrueMarkAggregateCodesReconciliationApplyResult> ReconcileAndApplyAsync(
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			params TrueMarkAnyCode[] aggregateCodes)
		{
			var reconciliations = await _service.ReconcileAggregateCodesAsync(aggregateCodes, itemsStatuses, _sellerInn, default);

			return await _service.ApplyAggregateCodesReconciliationAsync(_uow, reconciliations, _edoTaskId, _orderId, default);
		}

		private static IDictionary<string, EdoTaskItemTrueMarkStatus> Known() =>
			new Dictionary<string, EdoTaskItemTrueMarkStatus>();

		private static EdoTaskItemTrueMarkStatus ItemStatus(TrueMarkIdentificationCode bottle, string parentId) =>
			new EdoTaskItemTrueMarkStatus
			{
				ProductInstanceStatus = new ProductInstanceStatus
				{
					IdentificationCode = bottle.IdentificationCode,
					Status = ProductInstanceStatusEnum.Introduced,
					ParentId = parentId
				}
			};

		private void FitAnswer(TrueMarkGroupCode group) =>
			Answer(group, ProductInstanceStatusEnum.Introduced);

		private void FitAnswer(TrueMarkTransportCode pallet) =>
			Answer(
				pallet,
				ProductInstanceStatusEnum.Introduced,
				pallet.InnerGroupCodes.Select(x => x.IdentificationCode)
					.Concat(pallet.InnerTransportCodes.Select(x => x.RawCode))
					.Concat(pallet.InnerIdentificationCodes.Select(x => x.IdentificationCode)));

		private void Answer(TrueMarkGroupCode group, ProductInstanceStatusEnum status) =>
			Answer(group, status, group.InnerIdentificationCodes.Select(x => x.IdentificationCode));

		private void Answer(TrueMarkAnyCode code, ProductInstanceStatusEnum status, IEnumerable<string> childs)
		{
			var key = TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(code);

			_answers[key] = new ProductInstanceStatus
			{
				IdentificationCode = key,
				Status = status,
				Childs = childs.ToList(),
				OwnerInn = _sellerInn
			};
		}

		private TrueMarkTransportCode Pallet(TrueMarkTransportCode parent = null)
		{
			var pallet = new TrueMarkTransportCode { Id = _nextId++, RawCode = "pallet-" + _nextId };
			parent?.AddInnerTransportCode(pallet);
			_transportRepository.Data.Add(pallet);

			return pallet;
		}

		private TrueMarkGroupCode Group(TrueMarkTransportCode pallet = null, int bottlesCount = 2)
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

			pallet?.AddInnerGroupCode(group);
			_groupRepository.Data.Add(group);

			return group;
		}
	}
}
