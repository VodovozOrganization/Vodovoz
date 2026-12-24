using Edo.Admin;
using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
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
		private readonly ITrueMarkCodesValidator _codesValidator = Substitute.For<ITrueMarkCodesValidator>();
		private readonly GenericRepositoryFixture<TrueMarkGroupCode> _groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
		private readonly List<TrueMarkIdentificationCode> _poolCodes = new List<TrueMarkIdentificationCode>();
		private readonly TrueMarkTransportCode _transport = new TrueMarkTransportCode { Id = 1000, RawCode = "transport" };
		private readonly TrueMarkGroupCode _group = new TrueMarkGroupCode
		{
			Id = 1,
			GTIN = "group-gtin",
			SerialNumber = "group",
			RawCode = "group"
		};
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
				Substitute.For<IEdoOrderContactProvider>(),
				Substitute.For<ISaveCodesService>(),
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
		public async Task AliveGroupInUnfitPallet_GoesWhole_PalletIsNotRequested(bool resale)
		{
			_transport.AddInnerGroupCode(_group);
			UseAggregateAnswers(Answer(_group), Answer(_transport, ProductInstanceStatusEnum.Disaggregated));

			await HandleNewAsync(resale);

			AssertGoesWhole();
			Assert.Equal(_transport.Id, _group.ParentTransportCodeId);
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
		[InlineData(ProductInstanceStatusEnum.Disaggregated)]
		[InlineData(ProductInstanceStatusEnum.Retired)]
		[InlineData(null)]
		public async Task Resale_GroupCannotGoWhole_ConflictBeforeBuild_CodesAndLinksKept(ProductInstanceStatusEnum? status)
		{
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

		[Fact]
		public async Task OwnNeeds_GroupWithoutAnswerAndBottleInOtherOrder_GoesAsBottles_LinksUnlinked()
		{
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
			LeaveOnlyFirstBottleInTask();
			UseBottleInOtherOrder(_bottles[1]);
			UseAggregateAnswers(isGroupAnswered ? new[] { Answer(_group) } : Array.Empty<ProductInstanceStatus>());
			UseItemsAnswers(_otherOurInn);
			UseValidCodes(readyToSell: false);

			await HandleNewAsync(false);

			Assert.False(IsGroupDeleted());
			Assert.All(_bottles, x => Assert.Null(x.ParentGroupCodeId));
			var transferredCode = await CreateTransferCodeAsync(Assert.Single(GetTransferredItems()));
			Assert.Null(transferredCode.GroupCode);
			Assert.Same(_bottles[0], transferredCode.IndividualCode);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task OwnNeeds_PartOfGroupInTask_NoBottlesInOtherOrders_LinksKept(bool isGroupAnswered)
		{
			LeaveOnlyFirstBottleInTask();
			UseAggregateAnswers(isGroupAnswered ? new[] { Answer(_group) } : Array.Empty<ProductInstanceStatus>());

			await HandleNewAsync(false);

			Assert.Same(_task.Items.Single(), Assert.Single(_document.InventPositions).EdoTaskItem);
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
		[InlineData(true, false)]
		[InlineData(true, true)]
		[InlineData(false, false)]
		public async Task OwnNeeds_GroupInActiveDocument_AllBottlesReplacedFromPool_LinksKept(bool hasCheckCodes, bool hasResultCodes)
		{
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
		[InlineData(true)]
		[InlineData(false)]
		public async Task Resale_GroupInActiveDocument_CodeDuplicated_CodesAndLinksKept(bool hasCheckCodes)
		{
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

		private void UsePoolCodes() =>
			_poolCodeProvider
				.TakeValidCodeAsync(Arg.Any<ITrueMarkCodesPool>(), Arg.Any<GtinEntity>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var code = new TrueMarkIdentificationCode
					{
						Id = 100 + _poolCodes.Count,
						Gtin = "unit-gtin",
						SerialNumber = $"pool-{_poolCodes.Count}",
						RawCode = $"pool-{_poolCodes.Count}",
						CheckCodeValue = "check"
					};
					_poolCodes.Add(code);

					return Task.FromResult(code);
				});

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
