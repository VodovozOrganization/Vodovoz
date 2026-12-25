using Edo.Admin;
using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using Edo.Problems.Exception.EdoExceptions;
using Edo.Problems.Validation;
using Edo.Receipt.Dispatcher;
using Edo.Transfer;
using Edo.Transfer.Sender;
using EdoNotifications.Contracts;
using MassTransit;
using Microsoft.Extensions.Logging;
using NHibernate;
using NHibernate.Criterion;
using Notifications.Infrastructure;
using NSubstitute;
using NSubstitute.Extensions;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using Receipt.Dispatcher.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using TransactionalOutbox.MassTransit;
using TrueMark.Codes.Pool;
using TrueMark.Contracts;
using TrueMark.Contracts.Responses;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Cash;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Settings.Edo;
using Vodovoz.Settings.Nomenclature;
using Vodovoz.Settings.Organizations;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	/// <summary>
	/// Сверка упаковок чека с ЧЗ: до сборки чека и после переноса
	/// </summary>
	public class ReceiptGroupCodesReconciliationTests
	{
		private const string _sellerInn = "0000000000";
		private const string _otherOurInn = "1111111111";
		private const string _foreignInn = "2222222222";

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly IBus _bus = Substitute.For<IBus>();
		private readonly ITrueMarkApiClient _aggregatesTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly ITrueMarkApiClient _itemsTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly ITrueMarkCodesPoolCodeProvider _poolCodeProvider = Substitute.For<ITrueMarkCodesPoolCodeProvider>();
		private readonly ITrueMarkCodeRepository _codeRepository = Substitute.For<ITrueMarkCodeRepository>();
		private readonly IGenericRepository<GtinEntity> _gtinRepository = Substitute.For<IGenericRepository<GtinEntity>>();
		private readonly ITrueMarkCodesValidator _codesValidator = Substitute.For<ITrueMarkCodesValidator>();
		private readonly GenericRepositoryFixture<TrueMarkGroupCode> _groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
		private readonly List<TrueMarkIdentificationCode> _poolCodes = new List<TrueMarkIdentificationCode>();
		private readonly TrueMarkTransportCode _transport = new TrueMarkTransportCode { Id = 1000, RawCode = "transport" };
		private readonly TrueMarkTransportCode _poolTransport = new TrueMarkTransportCode { Id = 2000, RawCode = "pool-transport" };
		private readonly TrueMarkGroupCode _group = new TrueMarkGroupCode
		{
			Id = 1,
			GTIN = "group-gtin",
			SerialNumber = "group",
			RawCode = "group",
			CheckCodeKey = "93",
			CheckCodeValue = "group-check"
		};
		private readonly TrueMarkGroupCode _neighbourGroup = new TrueMarkGroupCode
		{
			Id = 3,
			GTIN = "group-gtin",
			SerialNumber = "neighbour-group",
			RawCode = "neighbour-group",
			CheckCodeKey = "93",
			CheckCodeValue = "neighbour-check"
		};
		private readonly ISaveCodesService _saveCodesService = Substitute.For<ISaveCodesService>();
		private Func<int, TrueMarkGroupCode> _getPoolCodeGroup = _ => null;
		private readonly List<TrueMarkIdentificationCode> _bottles = new List<TrueMarkIdentificationCode>();
		private readonly ReceiptEdoTask _task;
		private readonly EdoFiscalDocument _document;
		private readonly ForOwnNeedsReceiptEdoTaskHandler _ownNeedsHandler;
		private readonly ResaleReceiptEdoTaskHandler _resaleHandler;
		private readonly TransferSendPreparer _transferSendPreparer;

		public ReceiptGroupCodesReconciliationTests()
		{
			_task = CreateTask();
			_document = new EdoFiscalDocument { Index = 0, ReceiptEdoTask = _task, Stage = FiscalDocumentStage.Preparing };
			_task.FiscalDocuments.Add(_document);

			UsePreload<TrueMarkProductCode>();
			UsePreload<EdoTaskItem>();
			UsePoolCodes();
			UseAggregateAnswers(Answer(_group));
			_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { InstanceStatuses = new List<ProductInstanceStatus>() });

			_groupRepository.Data.Add(_group);
			_codeRepository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call => _groupRepository.Data.FirstOrDefault(x => x.Id == call.Arg<int>()));
			_gtinRepository.GetFirstOrDefault(Arg.Any<IUnitOfWork>(), Arg.Any<Expression<Func<GtinEntity, bool>>>())
				.Returns(call => _task.FormalEdoRequest.Order.OrderItems
					.SelectMany(x => x.Nomenclature.Gtins)
					.FirstOrDefault(call.Arg<Expression<Func<GtinEntity, bool>>>().Compile()));
			_codeRepository.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(new List<GroupCodeInEdoDocumentNode>()));
			_codeRepository.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<TrueMarkResultCodeUsageNode>>(new List<TrueMarkResultCodeUsageNode>()));

			var edoRepository = Substitute.For<IEdoRepository>();
			edoRepository.GetEdoOrganizationsAsync(Arg.Any<CancellationToken>())
				.Returns(new[]
				{
					new OrganizationEntity { Id = 1, INN = _sellerInn },
					new OrganizationEntity { Id = 2, INN = _otherOurInn }
				});

			var hierarchyService = CreateHierarchyService(edoRepository);

			UseValidCodes();

			var uowFactory = Substitute.For<IUnitOfWorkFactory>();
			var registrar = new EdoProblemRegistrar(_uow, uowFactory,
				new EdoTaskCustomSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemCustomSource>()),
				new EdoTaskExceptionSourcesPersister(uowFactory, new[] { new Edo.Problems.Exception.Sources.MissingCodeInPool() }),
				Substitute.For<INotificationPublisher<EdoNotificationMessage>>());
			var taskValidator = new EdoTaskValidator(
				Substitute.For<ILogger<EdoTaskValidator>>(),
				new EdoTaskValidatorsProvider(new EdoTaskValidatorsPersister(uowFactory, Array.Empty<IEdoTaskValidator>())),
				Substitute.For<IServiceProvider>(),
				registrar);
			var statusProviderFactory = new EdoTaskItemTrueMarkStatusProviderFactory(_itemsTrueMarkApi);
			var cancellationService = new EdoCancellationService(
				Substitute.For<ILogger<EdoCancellationService>>(),
				_uow,
				Substitute.For<IEdoCancellationValidator>(),
				registrar,
				hierarchyService,
				Substitute.For<IUnitOfWorkOutbox<IBus>>(),
				edoRepository,
				Substitute.For<IEdoSettings>());
			var receiptSettings = Substitute.For<IEdoReceiptSettings>();
			receiptSettings.MaxCodesInReceiptCount.Returns(1000);

			_ownNeedsHandler = new ForOwnNeedsReceiptEdoTaskHandler(
				Substitute.For<ILogger<ForOwnNeedsReceiptEdoTaskHandler>>(),
				_uow,
				taskValidator,
				registrar,
				statusProviderFactory,
				new TransferRequestCreator(edoRepository),
				edoRepository,
				receiptSettings,
				_codesValidator,
				new ReceiptTrueMarkCodesPool(_uow),
				_poolCodeProvider,
				_codeRepository,
				Substitute.For<IGenericRepository<TrueMarkProductCode>>(),
				_gtinRepository,
				Substitute.For<IEdoOrderContactProvider>(),
				_saveCodesService,
				Substitute.For<IOrganizationSettings>(),
				_bus,
				cancellationService,
				hierarchyService);

			_resaleHandler = new ResaleReceiptEdoTaskHandler(
				Substitute.For<ILogger<ResaleReceiptEdoTaskHandler>>(),
				_uow,
				taskValidator,
				statusProviderFactory,
				new TransferRequestCreator(edoRepository),
				_codesValidator,
				_codesValidator,
				receiptSettings,
				Substitute.For<IEdoOrderContactProvider>(),
				Substitute.For<ISaveCodesService>(),
				Substitute.For<IOrganizationSettings>(),
				_codeRepository,
				_bus,
				cancellationService,
				hierarchyService);

			_transferSendPreparer = new TransferSendPreparer(
				Substitute.For<ILogger<TransferSendPreparer>>(),
				_uow,
				Substitute.For<ITransferTaskRepository>(),
				Substitute.For<ITransferOrderHeaderPreparer>(),
				new TransferUpdDocumentBuilder(
					_codeRepository,
					Substitute.For<IEdoTransferSettings>(),
					Substitute.For<INomenclatureSettings>()),
				_codeRepository,
				registrar,
				_bus);
		}

		[Fact]
		public async Task OwnNeeds_UnfitGroupWithoutCheckCodes_DeletedAndReplacedFromPoolInSameItems()
		{
			ClearCheckCodes();
			UseAggregateAnswers(Answer(_group, ProductInstanceStatusEnum.Disaggregated));
			var items = _task.Items.ToArray();

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.Equal(items, _task.Items.ToArray());
			Assert.All(items, x => Assert.Contains(_poolCodes, code => ReferenceEquals(code, x.ProductCode.ResultCode)));
			Assert.True(IsGroupDeleted());
			Assert.All(_bottles, x => Assert.Null(x.ParentGroupCodeId));
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_UnfitGroupWithCheckCodes_DeletedAndBottlesGoWithOwnCodes()
		{
			UseAggregateAnswers(Answer(_group, ProductInstanceStatusEnum.Disaggregated));

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			Assert.Empty(_poolCodes);
			Assert.True(IsGroupDeleted());
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupWithoutAnswer_GoesAsBottles_LinksKept()
		{
			UseAggregateAnswers();

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task AliveGroup_GoesWhole_LinksKept(bool resale)
		{
			await HandleNewAsync(resale);

			AssertGoesWhole();
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task AliveGroupInUnfitPallet_GoesWhole_PalletUnlinked(bool resale)
		{
			UseGroupsOnPallet();
			UseAggregateAnswers(Answer(_group), Answer(_transport, ProductInstanceStatusEnum.Disaggregated));

			await HandleNewAsync(resale);

			AssertGoesWhole();
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertGroupKept();
			AssertNeighbourGroupKept();
			await _aggregatesTrueMarkApi.Received().GetProductInstanceInfoAsync(
				Arg.Is<IEnumerable<string>>(x => x.Single() == _group.IdentificationCode),
				Arg.Any<CancellationToken>());
			await _aggregatesTrueMarkApi.DidNotReceive().GetProductInstanceInfoAsync(
				Arg.Is<IEnumerable<string>>(x => x.Contains(_transport.RawCode)),
				Arg.Any<CancellationToken>());
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task BottlesWithoutGroup_AggregatesAreNotRequested(bool resale)
		{
			foreach(var bottle in _bottles)
			{
				_group.RemoveCode(bottle);
			}

			await HandleNewAsync(resale);

			AssertGoesAsBottles();
			Assert.Empty(_aggregatesTrueMarkApi.ReceivedCalls());
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task TrueMarkError_NothingSaved(bool resale)
		{
			_aggregatesTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { ErrorMessage = "недоступен" });

			await Assert.ThrowsAsync<EdoException>(() => HandleNewAsync(resale));

			AssertGroupKept();
			await AssertNotSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupUnfitAfterTransfer_ReceiptRebuiltWithBottles()
		{
			await HandleNewAsync(false);
			AssertGoesWhole();
			UseTransferCompleted();
			UseAggregateAnswers(Answer(_group, ProductInstanceStatusEnum.Disaggregated));

			await _ownNeedsHandler.HandleTransferComplete(_task, default);

			AssertGoesAsBottles();
			Assert.True(IsGroupDeleted());
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task AliveGroupAfterTransfer_GoesWhole(bool resale)
		{
			await HandleNewAsync(resale);
			UseTransferCompleted();

			await HandleTransferCompleteAsync(resale);

			AssertGoesWhole();
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(ProductInstanceStatusEnum.Disaggregated, true)]
		[InlineData(ProductInstanceStatusEnum.Retired, true)]
		[InlineData(null, true)]
		[InlineData(ProductInstanceStatusEnum.Disaggregated, false)]
		[InlineData(null, false)]
		public async Task Resale_GroupCannotGoWhole_ConflictBeforeBuild_CodesAndLinksKept(
			ProductInstanceStatusEnum? status,
			bool hasGroupCheckCode)
		{
			if(!hasGroupCheckCode)
			{
				ClearGroupCheckCode();
			}

			UseAggregateAnswers(status.HasValue ? new[] { Answer(_group, status.Value) } : Array.Empty<ProductInstanceStatus>());

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => HandleNewAsync(true));

			Assert.Contains($"Упаковка {_group.IdentificationCode}", exception.Message);
			Assert.Empty(_document.InventPositions);
			Assert.All(_task.Items, x => Assert.Null(x.ProductCode.ResultCode));
			AssertGroupKept();
			await AssertNotSentAsync();
		}

		[Fact]
		public async Task Resale_GroupUnfitAfterTransfer_Conflict_LinksKept()
		{
			await HandleNewAsync(true);
			UseTransferCompleted();
			UseAggregateAnswers(Answer(_group, ProductInstanceStatusEnum.Disaggregated));

			await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _resaleHandler.HandleTransferComplete(_task, default));

			AssertGroupKept();
			await AssertNotSentAsync();
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task OwnNeeds_GroupWithoutAnswerAndBottleInOtherOrder_GoesAsBottles_LinksUnlinked(bool hasGroupCheckCode)
		{
			if(!hasGroupCheckCode)
			{
				ClearGroupCheckCode();
			}

			UseAggregateAnswers();
			UseBottleInOtherOrder(_bottles[0]);

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.False(IsGroupDeleted());
			Assert.All(_bottles, x => Assert.Null(x.ParentGroupCodeId));
			Assert.Same(Assert.Single(_poolCodes), _task.Items[0].ProductCode.ResultCode);
			Assert.Same(_bottles[1], _task.Items[1].ProductCode.ResultCode);
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task OwnNeeds_PartOfGroupInTask_OtherBottleInOtherOrder_LinksUnlinked_TransferredAsBottle(bool isGroupAnswered)
		{
			UseGroupsOnPallet();
			LeaveOnlyFirstBottleInTask();
			UseBottleInOtherOrder(_bottles[1]);
			UseAggregateAnswers(isGroupAnswered ? new[] { Answer(_group) } : Array.Empty<ProductInstanceStatus>());
			UseItemsAnswers(_otherOurInn);
			UseValidCodes(readyToSell: false);

			await HandleNewAsync(false);

			Assert.False(IsGroupDeleted());
			Assert.All(_bottles, x => Assert.Null(x.ParentGroupCodeId));
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertNeighbourGroupKept();
			var transferredCode = await CreateTransferCodeAsync(Assert.Single(GetTransferredItems()));
			Assert.Null(transferredCode.GroupCode);
			Assert.Same(_bottles[0], transferredCode.IndividualCode);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task PartOfGroupInTask_NoBottlesInOtherOrders_GroupUnlinked(bool resale)
		{
			UseGroupsOnPallet();
			LeaveOnlyFirstBottleInTask();

			await HandleNewAsync(resale);

			var position = Assert.Single(_document.InventPositions);
			Assert.Same(_task.Items.Single(), position.EdoTaskItem);
			Assert.Same(_bottles[0], position.EdoTaskItem.ProductCode.ResultCode);
			Assert.False(IsGroupDeleted());
			AssertGroupUnlinked(_group, _bottles);
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_PartOfGroupWithoutAnswerInTask_BottleFromPool_LinksKept()
		{
			LeaveOnlyFirstBottleInTask();
			UseAggregateAnswers();

			await HandleNewAsync(false);

			var position = Assert.Single(_document.InventPositions);
			Assert.Same(Assert.Single(_poolCodes), position.EdoTaskItem.ProductCode.ResultCode);
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task GroupOnSeveralOrderItems_GoesWhole_ResultCodesAssigned(bool isResale)
		{
			SplitOrderItem();

			await HandleNewAsync(isResale);

			AssertGoesWhole();
			Assert.Equal(_bottles, _task.Items.Select(x => x.ProductCode.ResultCode));
			Assert.All(_task.Items, x => Assert.Equal(SourceProductCodeStatus.Accepted, x.ProductCode.SourceCodeStatus));
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(true, false, true)]
		[InlineData(true, true, true)]
		[InlineData(false, false, true)]
		[InlineData(true, false, false)]
		[InlineData(false, false, false)]
		public async Task OwnNeeds_GroupInActiveDocument_AllBottlesReplacedFromPool_LinksKept(
			bool hasCheckCodes,
			bool hasResultCodes,
			bool hasGroupCheckCode)
		{
			if(!hasGroupCheckCode)
			{
				ClearGroupCheckCode();
			}

			if(!hasCheckCodes)
			{
				ClearCheckCodes();
			}

			if(hasResultCodes)
			{
				foreach(var item in _task.Items)
				{
					item.ProductCode.ResultCode = item.ProductCode.SourceCode;
				}
			}

			UseGroupInActiveDocument();

			await HandleNewAsync(false);

			Assert.Equal(2, _poolCodes.Count);
			Assert.Equal(_task.Items, _document.InventPositions.Select(x => x.EdoTaskItem));
			Assert.Equal(_poolCodes, _task.Items.Select(x => x.ProductCode.ResultCode));
			Assert.Equal(_bottles, _task.Items.Select(x => x.ProductCode.SourceCode));
			Assert.All(_task.Items, x => Assert.Equal(SourceProductCodeStatus.Changed, x.ProductCode.SourceCodeStatus));
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(true, true)]
		[InlineData(false, true)]
		[InlineData(true, false)]
		[InlineData(false, false)]
		public async Task Resale_GroupInActiveDocument_CodeDuplicated_CodesAndLinksKept(bool hasCheckCodes, bool hasGroupCheckCode)
		{
			if(!hasGroupCheckCode)
			{
				ClearGroupCheckCode();
			}

			if(!hasCheckCodes)
			{
				ClearCheckCodes();
			}

			UseGroupInActiveDocument();

			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(() => HandleNewAsync(true));

			Assert.Equal($"Упаковка {_group.IdentificationCode} указана в документе задачи 77", exception.Message);
			Assert.Empty(_document.InventPositions);
			Assert.All(_task.Items, x => Assert.Null(x.ProductCode.ResultCode));
			AssertGroupKept();
			await AssertNotSentAsync();
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task OwnNeeds_GroupInActiveDocumentWithBottleInOtherOrder_LinksKept(bool isWholeGroupInTask)
		{
			if(!isWholeGroupInTask)
			{
				LeaveOnlyFirstBottleInTask();
			}
			UseBottleInOtherOrder(_bottles[1]);
			UseGroupInActiveDocument();

			await HandleNewAsync(false);

			Assert.All(_document.InventPositions, x => Assert.Null(x.GroupCode));
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		public async Task OwnNeeds_ForeignGroupWithBottlesOutside_GoesAsBottles_LinksKept(int bottlesOutsideCount)
		{
			UseForeignGroupWithBottlesOutside(bottlesOutsideCount);

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		public async Task Resale_ForeignGroupWithBottlesOutside_ConflictWithOwnerReason(int bottlesOutsideCount)
		{
			UseForeignGroupWithBottlesOutside(bottlesOutsideCount);

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(() => HandleNewAsync(true));

			Assert.Equal(
				$"Упаковка {_group.IdentificationCode}: в ЧЗ принадлежит другой организации",
				Assert.Single(exception.Conflicts));
			AssertGroupKept();
			await AssertNotSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_AliveGroupWithoutReplacements_EachCodeIsRequestedOnce()
		{
			UseItemsAnswers(_sellerInn);

			await HandleNewAsync(false);

			AssertGoesWhole();
			Assert.Equal(1, GetRequestsCount(_aggregatesTrueMarkApi));
			Assert.Equal(1, GetRequestsCount(_itemsTrueMarkApi));
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_CodesReplacedFromPool_ItemsAreRequestedAgain()
		{
			ClearCheckCodes();
			UseAggregateAnswers();
			UseItemsAnswers(_sellerInn);

			await HandleNewAsync(false);

			Assert.Equal(2, GetRequestsCount(_itemsTrueMarkApi));
			Assert.All(_poolCodes, x => Assert.Equal(1, GetRequestsCount(_itemsTrueMarkApi, x.IdentificationCode)));
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_CodesOfOtherOurOrganization_AllItemsGoToTransfer()
		{
			UseItemsAnswers(_otherOurInn);
			UseValidCodes(readyToSell: false);

			await HandleNewAsync(false);

			Assert.Equal(_task.Items.ToArray(), GetTransferredItems());
			Assert.Equal(EdoReceiptStatus.Transfering, _task.ReceiptStatus);
			Assert.Equal(1, GetRequestsCount(_itemsTrueMarkApi));
			AssertGroupKept();
		}

		[Fact]
		public async Task OwnNeeds_RebuildAfterTransfer_OnlyUnansweredGroupsAreRequested()
		{
			var groupOutsideReceipt = AddGroupToTask();
			UseItemsAnswers(_sellerInn);
			await HandleNewAsync(false);
			Assert.Equal(new[] { _group }, _document.InventPositions.Where(x => x.GroupCode != null).Select(x => x.GroupCode));
			UseTransferCompleted();
			UseAggregateAnswers(Answer(_group, ProductInstanceStatusEnum.Disaggregated));

			await _ownNeedsHandler.HandleTransferComplete(_task, default);

			Assert.All(_document.InventPositions, x => Assert.Null(x.GroupCode));
			Assert.True(IsGroupDeleted());
			Assert.Equal(1, GetRequestsCount(_aggregatesTrueMarkApi, _group.IdentificationCode));
			Assert.Equal(1, GetRequestsCount(_aggregatesTrueMarkApi, groupOutsideReceipt.IdentificationCode));
			// Проверка после переноса и проверка пересобранного чека
			Assert.Equal(2, GetRequestsCount(_itemsTrueMarkApi));
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupWithoutCheckCode_BottlesGoWithOwnCodes()
		{
			UseGroupsOnPallet();
			ClearGroupCheckCode();

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			Assert.Empty(_poolCodes);
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupAndBottlesWithoutCheckCode_BottlesFromPool()
		{
			ClearGroupCheckCode();
			ClearCheckCodes();

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.Equal(_poolCodes, _task.Items.Select(x => x.ProductCode.ResultCode));
			AssertGroupKept();
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupWithoutCheckCode_BottleWithoutCheckCodeFromPool()
		{
			ClearGroupCheckCode();
			_bottles[1].CheckCodeValue = null;

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.Same(_bottles[0], _task.Items[0].ProductCode.ResultCode);
			Assert.Same(Assert.Single(_poolCodes), _task.Items[1].ProductCode.ResultCode);
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupWithoutCheckCode_PoolEmpty_ProblemAndLinksKept()
		{
			UseGroupsOnPallet();
			ClearGroupCheckCode();
			_bottles[1].CheckCodeValue = null;
			UseEmptyPool();

			await Assert.ThrowsAsync<EdoProblemException>(() => HandleNewAsync(false));

			AssertGroupKept();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			AssertNeighbourGroupKept();
			await AssertNotSentAsync();
		}

		[Fact]
		public async Task Resale_GroupWithoutCheckCode_BottlesGoWithOwnCodes()
		{
			ClearGroupCheckCode();

			await HandleNewAsync(true);

			AssertGoesAsBottles();
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task Resale_GroupWithoutCheckCode_BottleWithoutCheckCode_MissingCodes_NothingChanged(bool allBottlesWithoutCheckCode)
		{
			UseGroupsOnPallet();
			ClearGroupCheckCode();

			if(allBottlesWithoutCheckCode)
			{
				ClearCheckCodes();
			}
			else
			{
				_bottles[1].CheckCodeValue = null;
			}

			await Assert.ThrowsAsync<ResaleMissingCodesException>(() => HandleNewAsync(true));

			AssertGroupKept();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			AssertNeighbourGroupKept();
			await AssertNotSentAsync();
		}

		[Theory]
		[InlineData(false, true, false)]
		[InlineData(false, false, true)]
		[InlineData(true, true, false)]
		[InlineData(true, false, true)]
		public async Task GroupWithPartialCheckCode_GoesAsBottles(bool resale, bool clearKey, bool clearValue)
		{
			ClearGroupCheckCode(clearKey, clearValue);

			await HandleNewAsync(resale);

			AssertGoesAsBottles();
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task BottlesOfGroupOnPallet_GroupAndPalletUnlinked_NeighbourKept_TransferredAsBottles(bool resale)
		{
			UseGroupsOnPallet();
			ClearGroupCheckCode();
			UseItemsAnswers(_otherOurInn);
			UseValidCodes(readyToSell: false);

			if(resale)
			{
				UseResultCodes();
			}

			await HandleNewAsync(resale);

			AssertGoesAsBottles();
			Assert.False(IsGroupDeleted());
			AssertGroupUnlinked(_group, _bottles);
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertNeighbourGroupKept();
			var transferredItems = GetTransferredItems();
			Assert.Equal(_task.Items.ToArray(), transferredItems);

			foreach(var item in transferredItems)
			{
				var transferredCode = await CreateTransferCodeAsync(item);
				Assert.Null(transferredCode.GroupCode);
				Assert.Same(item.ProductCode.SourceCode, transferredCode.IndividualCode);
				Assert.Null(transferredCode.IndividualCode.ParentTransportCodeId);
			}
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task AliveGroupOnPallet_TransferredWholeWithoutPallet(bool resale)
		{
			UseGroupsOnPallet();
			UseItemsAnswers(_otherOurInn);
			UseValidCodes(readyToSell: false);

			if(resale)
			{
				UseResultCodes();
			}

			await HandleNewAsync(resale);

			AssertGoesWhole();
			AssertGroupKept();
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertNeighbourGroupKept();
			var transferredCode = await CreateTransferCodeAsync(GetTransferredItems().First());
			Assert.Same(_group, transferredCode.GroupCode);
			Assert.Equal(_bottles.Count, transferredCode.Quantity);
			Assert.Null(transferredCode.GroupCode.ParentTransportCodeId);
		}

		[Fact]
		public async Task OwnNeeds_PoolCodeInGroupOnPallet_PoolCodeTreeDisaggregated_OwnLinksKept()
		{
			UseGroupsOnPallet();
			var poolGroup = AddPoolGroupOnPallet(4, 41);
			AddPoolGroupOnPallet(6, 71, 72);
			_getPoolCodeGroup = _ => poolGroup;
			ClearGroupCheckCode();
			ClearCheckCodes();

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.Equal(_poolCodes, _task.Items.Select(x => x.ProductCode.ResultCode));
			AssertPoolPalletDisaggregated();
			AssertGroupKept();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			Assert.Equal(_transport.Id, _neighbourGroup.ParentTransportCodeId);
			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_OneBottleOfGroupInActiveDocument_ReplacedFromPool_GroupAndPalletKept()
		{
			UseGroupsOnPallet();
			LeaveOnlyFirstBottleInTask();
			UseGroupInActiveDocument();
			UseBottleInOtherOrder(_bottles[0]);

			await HandleNewAsync(false);

			var position = Assert.Single(_document.InventPositions);
			Assert.Same(Assert.Single(_poolCodes), position.EdoTaskItem.ProductCode.ResultCode);
			AssertGroupKept();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			Assert.Equal(_transport.Id, _neighbourGroup.ParentTransportCodeId);
			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		// Паллета указана в действующем документе целиком: там указаны все её упаковки
		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task PartOfGroupOnPalletInActiveDocument_OwnCodeNotUsed_LinksKept(bool resale)
		{
			UseGroupsOnPallet();
			LeaveOnlyFirstBottleInTask();
			UseGroupInActiveDocument();

			if(resale)
			{
				var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(() => HandleNewAsync(true));

				Assert.Equal($"Упаковка {_group.IdentificationCode} указана в документе задачи 77", exception.Message);
				Assert.Empty(_document.InventPositions);
				Assert.All(_task.Items, x => Assert.Null(x.ProductCode.ResultCode));
				await AssertNotSentAsync();
			}
			else
			{
				await HandleNewAsync(false);

				var position = Assert.Single(_document.InventPositions);
				Assert.Same(Assert.Single(_poolCodes), position.EdoTaskItem.ProductCode.ResultCode);
				await AssertSentAsync();
			}

			AssertGroupKept();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			Assert.Equal(_transport.Id, _neighbourGroup.ParentTransportCodeId);
			AssertNeighbourGroupKept();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task CodesOfDifferentOrganizations_OnlyOtherOrganizationBottleTransferred_BothParentsUnlinked(bool resale)
		{
			UseGroupsOnPallet();
			LeaveOnlyFirstBottleInTask();
			var neighbourBottles = _neighbourGroup.InnerIdentificationCodes.ToList();
			var otherOrganizationItem = AddItemToTask(neighbourBottles[0]);
			UseAggregateAnswers(Answer(_group), Answer(_neighbourGroup));
			UseItemsOwners(x => x == neighbourBottles[0].IdentificationCode ? _otherOurInn : _sellerInn);
			UseValidCodes(readyToSell: false);

			if(resale)
			{
				UseResultCodes();
			}

			await HandleNewAsync(resale);

			Assert.Equal(new[] { _bottles[0], neighbourBottles[0] }, _task.Items.Select(x => x.ProductCode.ResultCode));
			var transferredCode = await CreateTransferCodeAsync(Assert.Single(GetTransferredItems(), x => x == otherOrganizationItem));
			Assert.Null(transferredCode.GroupCode);
			Assert.Same(neighbourBottles[0], transferredCode.IndividualCode);
			Assert.Single(GetTransferredItems());
			AssertGroupUnlinked(_group, _bottles);
			AssertGroupUnlinked(_neighbourGroup, neighbourBottles);
			AssertPalletUnlinked(_group, _neighbourGroup);
		}

		[Fact]
		public async Task OwnNeeds_MixedReceipt_OwnCodesParentsUnlinked_PoolCodeTreeDisaggregated()
		{
			UseGroupsOnPallet();
			var bottleGroupBottles = _neighbourGroup.InnerIdentificationCodes.ToList();
			var poolGroup = AddPoolGroupOnPallet(4, 41);
			var otherGroup = AddGroupOnPallet(5, 61, 62);
			var otherGroupBottles = otherGroup.InnerIdentificationCodes.ToList();
			_getPoolCodeGroup = _ => poolGroup;
			var bottleItem = AddItemToTask(bottleGroupBottles[0]);
			var poolItem = AddItemToTask(new TrueMarkIdentificationCode
			{
				Id = 9,
				Gtin = "unit-gtin",
				SerialNumber = "bottle-9",
				RawCode = "bottle-9"
			});
			UseAggregateAnswers(Answer(_group), Answer(_neighbourGroup));

			await HandleNewAsync(false);

			Assert.Single(_document.InventPositions, x => x.GroupCode == _group);
			Assert.Single(_document.InventPositions, x => x.EdoTaskItem == bottleItem);
			Assert.Single(_document.InventPositions, x => x.EdoTaskItem == poolItem);
			Assert.Same(bottleGroupBottles[0], bottleItem.ProductCode.ResultCode);
			Assert.Same(Assert.Single(_poolCodes), poolItem.ProductCode.ResultCode);
			AssertPalletUnlinked(_group, _neighbourGroup, otherGroup);
			AssertGroupKept();
			AssertGroupUnlinked(_neighbourGroup, bottleGroupBottles);
			Assert.Equal(otherGroupBottles, otherGroup.InnerIdentificationCodes);
			AssertPoolPalletDisaggregated();
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_RejectedOwnCodeReplacedFromPool_ItsGroupKept()
		{
			UseGroupsOnPallet();
			LeaveOnlyFirstBottleInTask();
			var item = _task.Items.Single();
			UseRejectedCodeOnce(item);

			await HandleNewAsync(false);

			Assert.Same(_bottles[0], item.ProductCode.SourceCode);
			Assert.Same(Assert.Single(_poolCodes), item.ProductCode.ResultCode);
			Assert.Equal(SourceProductCodeStatus.Changed, item.ProductCode.SourceCodeStatus);
			Assert.Same(item, Assert.Single(_document.InventPositions).EdoTaskItem);
			AssertGroupKept();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_RejectedBottleOfGroupWithoutCheckCode_OnlyItReplaced()
		{
			ClearGroupCheckCode();
			UseRejectedCodeOnce(_task.Items[0]);

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.Same(Assert.Single(_poolCodes), _task.Items[0].ProductCode.ResultCode);
			Assert.Equal(SourceProductCodeStatus.Changed, _task.Items[0].ProductCode.SourceCodeStatus);
			Assert.Same(_bottles[1], _task.Items[1].ProductCode.ResultCode);
			Assert.Equal(SourceProductCodeStatus.Accepted, _task.Items[1].ProductCode.SourceCodeStatus);
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(1, 2, 3, 4)]
		[InlineData(1, 3)]
		public async Task OwnNeeds_RejectedBottlesOfTwoGroups_GroupWithReplacedCodesGoesAsBottles(params int[] rejectedCodeIds)
		{
			var group = AddGroupToTask();
			group.CheckCodeKey = "93";
			group.CheckCodeValue = "group-2-check";
			((OrderItemEntityFixture)_task.FormalEdoRequest.Order.OrderItems.Single()).SetMoneyDiscount(0.01m);
			UseAggregateAnswers(Answer(_group), Answer(group));
			UseRejectedCodes(rejectedCodeIds);

			await HandleNewAsync(false);

			Assert.Equal(4, _document.InventPositions.Count);
			Assert.All(_document.InventPositions, x => Assert.Null(x.GroupCode));
			var resultCodes = _document.InventPositions.Select(x => x.EdoTaskItem.ProductCode.ResultCode).ToList();
			Assert.Equal(4, resultCodes.Distinct().Count());
			Assert.All(resultCodes, x => Assert.DoesNotContain(x.Id, rejectedCodeIds));
			Assert.All(_poolCodes, x => Assert.Contains(x, resultCodes));
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_RejectedPoolCodeInGroup_ReplacedFromPool()
		{
			LeaveOnlyFirstBottleInTask();
			_group.RemoveCode(_bottles[0]);
			_bottles[0].CheckCodeValue = null;
			var poolGroup = AddPoolGroupOnPallet(4, 41);
			_getPoolCodeGroup = index => index == 0 ? poolGroup : null;
			var item = _task.Items.Single();
			var isRejected = false;
			_codesValidator
				.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var isValid = isRejected;
					isRejected = true;

					return new TrueMarkTaskValidationResult(new[]
					{
						new TrueMarkCodeValidationResult(item.ProductCode.ResultCode, item) { IsValid = isValid }
					});
				});

			await HandleNewAsync(false);

			Assert.Equal(2, _poolCodes.Count);
			Assert.Same(_poolCodes[1], item.ProductCode.ResultCode);
			AssertPoolPalletDisaggregated();
			await AssertSentAsync();
		}

		[Fact]
		public async Task OwnNeeds_GroupSumNotSplit_BottlesWithOwnCodes_ParentsUnlinked_NeighbourKept()
		{
			UseGroupsOnPallet();
			var orderItem = (OrderItemEntityFixture)_task.FormalEdoRequest.Order.OrderItems.Single();
			orderItem.SetPrice(50.50m);
			orderItem.SetMoneyDiscount(0.01m);

			await HandleNewAsync(false);

			AssertGoesAsBottles();
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			Assert.Empty(_poolCodes);
			AssertGroupUnlinked(_group, _bottles);
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		[Theory]
		[InlineData(0)]
		[InlineData(1)]
		[InlineData(2)]
		[InlineData(3)]
		public async Task OwnNeeds_GoodsCountForGroup(int goodsCount)
		{
			UseGroupsOnPallet();
			((OrderItemEntityFixture)_task.FormalEdoRequest.Order.OrderItems.Single()).SetCount(goodsCount);
			AddUnmarkedOrderItem();
			var items = _task.Items.ToList();

			await HandleNewAsync(false);

			if(goodsCount == 0)
			{
				Assert.Empty(_task.Items);
				Assert.All(_document.InventPositions, x => Assert.Null(x.EdoTaskItem));
				Assert.All(_document.InventPositions, x => Assert.Null(x.GroupCode));
				AssertGroupKept();
				Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
			}
			else if(goodsCount < _bottles.Count)
			{
				var position = Assert.Single(_document.InventPositions, x => x.EdoTaskItem != null);
				Assert.Same(items[0], position.EdoTaskItem);
				Assert.Same(_bottles[0], items[0].ProductCode.ResultCode);
				Assert.Empty(_poolCodes);
				Assert.DoesNotContain(items[1], _task.Items);
				await _saveCodesService.Received(1).SaveCodeToPool(items[1].ProductCode, Arg.Any<CancellationToken>());
				AssertGroupUnlinked(_group, _bottles);
				AssertPalletUnlinked(_group, _neighbourGroup);
			}
			else
			{
				Assert.Single(_document.InventPositions, x => x.GroupCode == _group);
				Assert.Equal(goodsCount - _bottles.Count, _document.InventPositions.Count(x => x.EdoTaskItem != null));
				AssertGroupKept();
				AssertPalletUnlinked(_group, _neighbourGroup);
			}

			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		[Fact]
		public async Task Resale_RepeatedHandleNew_GroupWithoutCheckCode_RebuiltWithBottles()
		{
			UseGroupsOnPallet();
			await HandleNewAsync(true);
			AssertGoesWhole();
			ClearGroupCheckCode();
			_bus.ClearReceivedCalls();
			_uow.ClearReceivedCalls();

			await HandleNewAsync(true);

			AssertGoesAsBottles();
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			AssertGroupUnlinked(_group, _bottles);
			AssertPalletUnlinked(_group, _neighbourGroup);
			AssertNeighbourGroupKept();
			await AssertSentAsync();
		}

		private Task HandleNewAsync(bool resale)
		{
			_task.FormalEdoRequest.Order.Client.ReasonForLeaving = resale ? ReasonForLeaving.Resale : ReasonForLeaving.ForOwnNeeds;

			return resale ? _resaleHandler.HandleNewReceipt(_task, default) : _ownNeedsHandler.HandleNewReceipt(_task, default);
		}

		private Task HandleTransferCompleteAsync(bool resale) =>
			resale ? _resaleHandler.HandleTransferComplete(_task, default) : _ownNeedsHandler.HandleTransferComplete(_task, default);

		/// <summary>
		/// Чек собран и ждал переноса, дальше проверяется только завершение переноса
		/// </summary>
		private void UseTransferCompleted()
		{
			_task.ReceiptStatus = EdoReceiptStatus.Transfering;
			_bus.ClearReceivedCalls();
			_uow.ClearReceivedCalls();
			_aggregatesTrueMarkApi.ClearReceivedCalls();
			_itemsTrueMarkApi.ClearReceivedCalls();
		}

		private void AssertGoesWhole()
		{
			var position = Assert.Single(_document.InventPositions);
			Assert.Same(_group, position.GroupCode);
			Assert.Equal(_bottles.Count, position.Quantity);
		}

		private void AssertGoesAsBottles()
		{
			Assert.Equal(_bottles.Count, _document.InventPositions.Count);
			Assert.All(_document.InventPositions, x => Assert.Null(x.GroupCode));
			Assert.All(_document.InventPositions, x => Assert.NotNull(x.EdoTaskItem));
		}

		private void AssertGroupKept()
		{
			Assert.False(IsGroupDeleted());
			Assert.All(_bottles, x => Assert.Equal(_group.Id, x.ParentGroupCodeId));
		}

		private bool IsGroupDeleted() =>
			_uow.ReceivedCalls().Any(x => x.GetMethodInfo().Name == "DeleteAsync" && ReferenceEquals(x.GetArguments()[0], _group));

		private async Task AssertSentAsync()
		{
			Assert.Equal(EdoReceiptStatus.Sending, _task.ReceiptStatus);
			await _bus.ReceivedWithAnyArgs(1).Publish(default(ReceiptReadyToSendEvent), default);
			await _uow.ReceivedWithAnyArgs(1).CommitAsync(default);
		}

		private async Task AssertNotSentAsync()
		{
			Assert.Empty(_bus.ReceivedCalls());
			await _uow.DidNotReceiveWithAnyArgs().CommitAsync(default);
		}

		private EdoTaskItem[] GetTransferredItems()
		{
			var iteration = _uow.ReceivedCalls()
				.Where(x => x.GetMethodInfo().Name == nameof(IUnitOfWork.SaveAsync))
				.Select(x => x.GetArguments()[0])
				.OfType<TransferEdoRequestIteration>()
				.Single();

			return Assert.Single(iteration.TransferEdoRequests).TransferedItems.ToArray();
		}

		/// <summary>
		/// Строка переноса, которую по строке чека создаёт подготовка переноса
		/// </summary>
		private Task<TransferOrderTrueMarkCode> CreateTransferCodeAsync(EdoTaskItem taskItem)
		{
			var parameterTypes = new[]
			{
				typeof(ReceiptEdoTask),
				typeof(EdoTaskItem),
				typeof(IEnumerable<GroupGtinEntity>),
				typeof(IEnumerable<GtinEntity>),
				typeof(CancellationToken)
			};
			var method = typeof(TransferSendPreparer)
				.GetMethod("CreateTransferCodeItem", BindingFlags.Instance | BindingFlags.NonPublic, null, parameterTypes, null);

			return (Task<TransferOrderTrueMarkCode>)method.Invoke(
				_transferSendPreparer,
				new object[] { _task, taskItem, Array.Empty<GroupGtinEntity>(), Array.Empty<GtinEntity>(), CancellationToken.None });
		}

		private static int GetRequestsCount(ITrueMarkApiClient trueMarkApi, string code = null) =>
			trueMarkApi.ReceivedCalls()
				.Select(x => (IEnumerable<string>)x.GetArguments()[0])
				.Count(x => code is null || x.Contains(code));

		/// <summary>
		/// Коды задачи валидны, статусы для проверки берутся из провайдера
		/// </summary>
		private void UseValidCodes(bool readyToSell = true) =>
			_codesValidator
				.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(async call =>
				{
					await call.Arg<EdoTaskItemTrueMarkStatusProvider>().GetItemsStatusesAsync(default);

					return new TrueMarkTaskValidationResult(new[]
					{
						new TrueMarkCodeValidationResult { IsValid = true, ReadyToSell = readyToSell }
					});
				});

		/// <summary>
		/// ЧЗ отвечает по каждому запрошенному коду: в обороте, в упаковке, кроме бутылок вне её
		/// </summary>
		private void UseItemsAnswers(string ownerInn, params TrueMarkIdentificationCode[] bottlesOutsideGroup)
		{
			var codesOutsideGroup = bottlesOutsideGroup.Select(x => x.IdentificationCode).ToArray();

			_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(call => new ProductInstancesInfoResponse
				{
					InstanceStatuses = call.Arg<IEnumerable<string>>()
						.Select(x => new ProductInstanceStatus
						{
							IdentificationCode = x,
							Status = ProductInstanceStatusEnum.Introduced,
							ParentId = codesOutsideGroup.Contains(x) ? "other-group" : _group.IdentificationCode,
							OwnerInn = ownerInn
						})
						.ToList()
				});
		}

		/// <summary>
		/// Упаковка в обороте у чужой организации, в её составе вместо части бутылок посторонние коды
		/// </summary>
		private void UseForeignGroupWithBottlesOutside(int bottlesOutsideCount)
		{
			var bottlesOutside = _bottles.Take(bottlesOutsideCount).ToArray();
			var answer = Answer(_group);
			answer.OwnerInn = _foreignInn;
			answer.Childs = _bottles.Except(bottlesOutside).Select(x => x.IdentificationCode).DefaultIfEmpty("foreign-bottle").ToList();

			UseAggregateAnswers(answer);
			UseItemsAnswers(_sellerInn, bottlesOutside);
		}

		private void UseBottleInOtherOrder(TrueMarkIdentificationCode bottle) =>
			_codeRepository.GetResultCodeUsagesAsync(Arg.Is<IEnumerable<int>>(x => x.Contains(bottle.Id)), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<TrueMarkResultCodeUsageNode>>(new[]
				{
					new TrueMarkResultCodeUsageNode { Code = bottle, OrderId = 2, ProductCodeId = 500 }
				}));

		private void UseGroupInActiveDocument() =>
			_codeRepository
				.GetGroupCodesInActiveEdoDocumentsAsync(
					Arg.Is<IEnumerable<int>>(x => x.Contains(_group.Id)),
					Arg.Any<int>(),
					Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(new[]
				{
					new GroupCodeInEdoDocumentNode { GroupCodeId = _group.Id, EdoTaskId = 77 }
				}));

		/// <summary>
		/// В задаче и заказе одна бутылка упаковки, вторая отсканирована не была
		/// </summary>
		private void LeaveOnlyFirstBottleInTask()
		{
			_task.Items.RemoveAt(1);
			((OrderItemEntityFixture)_task.FormalEdoRequest.Order.OrderItems.Single()).SetCount(1);
		}

		/// <summary>
		/// Товар заказа разделён на две строки по одной бутылке
		/// </summary>
		private void SplitOrderItem()
		{
			var order = _task.FormalEdoRequest.Order;
			var orderItem = (OrderItemEntityFixture)order.OrderItems.Single();
			orderItem.SetCount(1);

			var secondOrderItem = new OrderItemEntityFixture { Id = 2, Order = order, Nomenclature = orderItem.Nomenclature };
			secondOrderItem.SetCount(1);
			secondOrderItem.SetPrice(100);
			order.OrderItems.Add(secondOrderItem);
		}

		/// <summary>
		/// Вторая упаковка задачи из двух бутылок, в заказе достаточно товара для обеих
		/// </summary>
		private TrueMarkGroupCode AddGroupToTask()
		{
			var group = new TrueMarkGroupCode { Id = 2, GTIN = "group-gtin", SerialNumber = "group-2", RawCode = "group-2" };
			_groupRepository.Data.Add(group);
			((OrderItemEntityFixture)_task.FormalEdoRequest.Order.OrderItems.Single()).SetCount(4);
			AddBottlesToTask(_task, group, 3, 4);

			return group;
		}

		private void ClearCheckCodes()
		{
			foreach(var bottle in _bottles)
			{
				bottle.CheckCodeValue = null;
			}
		}

		private void UseAggregateAnswers(params ProductInstanceStatus[] answers) =>
			_aggregatesTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { InstanceStatuses = answers.ToList() });

		/// <summary>
		/// Строка ответа ЧЗ с составом по текущим связям в нашей базе
		/// </summary>
		private static ProductInstanceStatus Answer(
			TrueMarkAnyCode code,
			ProductInstanceStatusEnum status = ProductInstanceStatusEnum.Introduced) =>
			new ProductInstanceStatus
			{
				IdentificationCode = TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(code),
				Status = status,
				Childs = code.GetInnerCodes().Select(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode).ToList(),
				OwnerInn = _sellerInn
			};

		private void UsePoolCodes()
		{
			_poolCodeProvider
				.TakeValidCodeAsync(Arg.Any<ITrueMarkCodesPool>(), Arg.Any<GtinEntity>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(TakePoolCode()));
			_poolCodeProvider
				.TakeValidCodeAsync(
					Arg.Any<ITrueMarkCodesPool>(),
					Arg.Any<IEnumerable<GtinEntity>>(),
					Arg.Any<string>(),
					Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(TakePoolCode()));
		}

		/// <summary>
		/// Код из пула; лежит в упаковке, если её задаёт <see cref="_getPoolCodeGroup"/> по номеру кода
		/// </summary>
		private TrueMarkIdentificationCode TakePoolCode()
		{
			var code = new TrueMarkIdentificationCode
			{
				Id = 100 + _poolCodes.Count,
				Gtin = "unit-gtin",
				SerialNumber = $"pool-{_poolCodes.Count}",
				RawCode = $"pool-{_poolCodes.Count}",
				CheckCodeValue = "check"
			};
			_getPoolCodeGroup(_poolCodes.Count)?.AddInnerIdentificationCode(code);
			_poolCodes.Add(code);

			return code;
		}

		/// <summary>
		/// В пуле нет кодов
		/// </summary>
		private void UseEmptyPool() =>
			_poolCodeProvider
				.TakeValidCodeAsync(Arg.Any<ITrueMarkCodesPool>(), Arg.Any<GtinEntity>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns<Task<TrueMarkIdentificationCode>>(call => throw new EdoCodePoolMissingCodeException());

		/// <summary>
		/// Упаковка задачи и соседняя упаковка из двух бутылок вне задачи лежат на паллете
		/// </summary>
		private void UseGroupsOnPallet()
		{
			AddBottlesToGroup(_neighbourGroup, 51, 52);
			_groupRepository.Data.Add(_neighbourGroup);
			_transport.AddInnerGroupCode(_group);
			_transport.AddInnerGroupCode(_neighbourGroup);
		}

		/// <summary>
		/// Упаковка на паллете задачи с бутылками вне задачи
		/// </summary>
		private TrueMarkGroupCode AddGroupOnPallet(int id, params int[] bottleIds)
		{
			var group = new TrueMarkGroupCode
			{
				Id = id,
				GTIN = "group-gtin",
				SerialNumber = $"group-{id}",
				RawCode = $"group-{id}",
				CheckCodeKey = "93",
				CheckCodeValue = $"check-{id}"
			};
			AddBottlesToGroup(group, bottleIds);
			_groupRepository.Data.Add(group);
			_transport.AddInnerGroupCode(group);

			return group;
		}

		/// <summary>
		/// Упаковка на отдельной паллете кодов пула
		/// </summary>
		private TrueMarkGroupCode AddPoolGroupOnPallet(int id, params int[] bottleIds)
		{
			var group = AddGroupOnPallet(id, bottleIds);
			_transport.RemoveCode(group);
			_poolTransport.AddInnerGroupCode(group);

			return group;
		}

		/// <summary>
		/// У всех кодов паллеты кодов пула сняты родители
		/// </summary>
		private void AssertPoolPalletDisaggregated()
		{
			Assert.All(_poolTransport.InnerGroupCodes, x => Assert.Null(x.ParentTransportCodeId));
			Assert.All(
				_poolTransport.InnerGroupCodes.SelectMany(x => x.InnerIdentificationCodes),
				x =>
				{
					Assert.Null(x.ParentGroupCodeId);
					Assert.Null(x.ParentTransportCodeId);
				});
		}

		private static void AddBottlesToGroup(TrueMarkGroupCode group, params int[] ids)
		{
			foreach(var id in ids)
			{
				group.AddInnerIdentificationCode(new TrueMarkIdentificationCode
				{
					Id = id,
					Gtin = "unit-gtin",
					SerialNumber = $"bottle-{id}",
					RawCode = $"bottle-{id}",
					CheckCodeValue = "check"
				});
			}
		}

		/// <summary>
		/// Элемент задачи с отсканированным кодом, товара в заказе на одну бутылку больше
		/// </summary>
		private EdoTaskItem AddItemToTask(TrueMarkIdentificationCode code)
		{
			var orderItem = (OrderItemEntityFixture)_task.FormalEdoRequest.Order.OrderItems.Single();
			orderItem.SetCount(orderItem.Count + 1);
			var item = new EdoTaskItem
			{
				Id = code.Id,
				CustomerEdoTask = _task,
				ProductCode = new AutoTrueMarkProductCode { Id = code.Id, SourceCode = code }
			};
			_task.Items.Add(item);

			return item;
		}

		/// <summary>
		/// Немаркированный товар заказа: сумма заказа не нулевая при любом количестве маркированного товара
		/// </summary>
		private void AddUnmarkedOrderItem()
		{
			var order = _task.FormalEdoRequest.Order;
			var nomenclature = new NomenclatureEntity { Id = 2, IsAccountableInTrueMark = false };
			nomenclature.VatRateVersions.Add(new VatRateVersion
			{
				StartDate = new DateTime(2000, 1, 1),
				VatRate = new VatRate { VatRateValue = 0m }
			});
			var orderItem = new OrderItemEntityFixture { Id = 3, Order = order, Nomenclature = nomenclature };
			orderItem.SetCount(1);
			orderItem.SetPrice(10);
			order.OrderItems.Add(orderItem);
		}

		private void ClearGroupCheckCode(bool clearKey = true, bool clearValue = true)
		{
			if(clearKey)
			{
				_group.CheckCodeKey = null;
			}

			if(clearValue)
			{
				_group.CheckCodeValue = null;
			}
		}

		/// <summary>
		/// Отсканированные коды уже назначены итоговыми, как у чека, подготовленного раньше
		/// </summary>
		private void UseResultCodes()
		{
			foreach(var item in _task.Items)
			{
				item.ProductCode.ResultCode = item.ProductCode.SourceCode;
			}
		}

		/// <summary>
		/// ЧЗ при первой проверке отклоняет код элемента, дальше коды валидны
		/// </summary>
		private void UseRejectedCodeOnce(EdoTaskItem rejectedItem)
		{
			var isRejected = false;

			_codesValidator
				.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(async call =>
				{
					await call.Arg<EdoTaskItemTrueMarkStatusProvider>().GetItemsStatusesAsync(default);

					if(isRejected)
					{
						return new TrueMarkTaskValidationResult(new[] { new TrueMarkCodeValidationResult() });
					}

					isRejected = true;

					return new TrueMarkTaskValidationResult(new[]
					{
						new TrueMarkCodeValidationResult(rejectedItem.ProductCode.ResultCode, rejectedItem) { IsValid = false }
					});
				});
		}

		/// <summary>
		/// ЧЗ при каждой проверке отклоняет указанные коды, остальные валидны
		/// </summary>
		private void UseRejectedCodes(params int[] rejectedCodeIds) =>
			_codesValidator
				.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(async call =>
				{
					await call.Arg<EdoTaskItemTrueMarkStatusProvider>().GetItemsStatusesAsync(default);

					return new TrueMarkTaskValidationResult(_task.Items
						.Select(x =>
						{
							var isValid = !rejectedCodeIds.Contains(x.ProductCode.ResultCode.Id);

							return new TrueMarkCodeValidationResult(x.ProductCode.ResultCode, x) { IsValid = isValid, ReadyToSell = isValid };
						})
						.ToArray());
				});

		/// <summary>
		/// ЧЗ отвечает по каждому запрошенному коду: в обороте, родитель - упаковка кода в нашей базе, владелец - по коду
		/// </summary>
		private void UseItemsOwners(Func<string, string> getOwnerInn) =>
			_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(call => new ProductInstancesInfoResponse
				{
					InstanceStatuses = call.Arg<IEnumerable<string>>()
						.Select(x => new ProductInstanceStatus
						{
							IdentificationCode = x,
							Status = ProductInstanceStatusEnum.Introduced,
							ParentId = _groupRepository.Data
								.FirstOrDefault(group => group.InnerIdentificationCodes.Any(code => code.IdentificationCode == x))
								?.IdentificationCode,
							OwnerInn = getOwnerInn(x)
						})
						.ToList()
				});

		private void AssertPalletUnlinked(params TrueMarkGroupCode[] groups)
		{
			Assert.Empty(_transport.InnerGroupCodes);
			Assert.All(groups, x => Assert.Null(x.ParentTransportCodeId));
		}

		private void AssertNeighbourGroupKept()
		{
			Assert.Equal(2, _neighbourGroup.InnerIdentificationCodes.Count);
			Assert.All(_neighbourGroup.InnerIdentificationCodes, x => Assert.Equal(_neighbourGroup.Id, x.ParentGroupCodeId));
		}

		private void AssertGroupUnlinked(TrueMarkGroupCode group, IEnumerable<TrueMarkIdentificationCode> bottles)
		{
			Assert.Empty(group.InnerIdentificationCodes);
			Assert.All(bottles, x => Assert.Null(x.ParentGroupCodeId));
		}

		private void UsePreload<T>() where T : class
		{
			var query = Substitute.For<IQueryOver<T, T>, ISupportSelectModeQueryOver<T, T>>();
			query.ReturnsForAll<IQueryOver<T, T>>(query);
			query.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<T>());
			_uow.Session.QueryOver<T>().Returns(query);
		}

		private TrueMarkCodeHierarchyService CreateHierarchyService(IEdoRepository edoRepository)
		{
			var transportRepository = new GenericRepositoryFixture<TrueMarkTransportCode>();
			transportRepository.Data.Add(_transport);
			transportRepository.Data.Add(_poolTransport);

			return new TrueMarkCodeHierarchyService(
				Substitute.For<ILogger<TrueMarkCodeHierarchyService>>(),
				_uow,
				_groupRepository,
				transportRepository,
				new GenericRepositoryFixture<EdoUpdInventPositionCode>(),
				new GenericRepositoryFixture<UpdProductCode>(),
				new GenericRepositoryFixture<FiscalInventPosition>(),
				new GenericRepositoryFixture<TransferOrderTrueMarkCode>(),
				_codeRepository,
				_aggregatesTrueMarkApi,
				edoRepository);
		}

		private ReceiptEdoTask CreateTask()
		{
			var nomenclature = new NomenclatureEntity { Id = 1, IsAccountableInTrueMark = true };
			nomenclature.Gtins.Add(new GtinEntity { Id = 1, GtinNumber = "unit-gtin", Nomenclature = nomenclature });
			nomenclature.GroupGtins.Add(new GroupGtinEntity { Id = 1, GtinNumber = "group-gtin", CodesCount = 2, Nomenclature = nomenclature });
			nomenclature.VatRateVersions.Add(new VatRateVersion
			{
				StartDate = new DateTime(2000, 1, 1),
				VatRate = new VatRate { VatRateValue = 0m }
			});
			var order = new OrderEntityFixture
			{
				Id = 1,
				Contract = new CounterpartyContractEntity { Organization = new OrganizationEntity { Id = 1, INN = _sellerInn } }
			};
			order.SetClient(new CounterpartyEntity());
			order.SetDeliveryDate(DateTime.Today);
			var orderItem = new OrderItemEntityFixture { Id = 1, Order = order, Nomenclature = nomenclature };
			orderItem.SetCount(2);
			orderItem.SetPrice(100);
			order.OrderItems.Add(orderItem);

			var task = new ReceiptEdoTask
			{
				Id = 5,
				Problems = new ObservableList<EdoTaskProblem>(),
				FormalEdoRequest = new PrimaryEdoRequest { Order = order }
			};

			AddBottlesToTask(task, _group, 1, 2);
			_bottles.AddRange(_group.InnerIdentificationCodes);

			return task;
		}

		private static void AddBottlesToTask(ReceiptEdoTask task, TrueMarkGroupCode group, params int[] ids)
		{
			foreach(var id in ids)
			{
				var bottle = new TrueMarkIdentificationCode
				{
					Id = id,
					Gtin = "unit-gtin",
					SerialNumber = $"bottle-{id}",
					RawCode = $"bottle-{id}",
					CheckCodeValue = "check"
				};
				group.AddInnerIdentificationCode(bottle);
				task.Items.Add(new EdoTaskItem
				{
					Id = id,
					CustomerEdoTask = task,
					ProductCode = new AutoTrueMarkProductCode { Id = id, SourceCode = bottle }
				});
			}
		}
	}
}
