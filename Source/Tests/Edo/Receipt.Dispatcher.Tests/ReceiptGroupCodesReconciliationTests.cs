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

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly IBus _bus = Substitute.For<IBus>();
		private readonly ITrueMarkApiClient _aggregatesTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly ITrueMarkApiClient _itemsTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly ITrueMarkCodesPoolCodeProvider _poolCodeProvider = Substitute.For<ITrueMarkCodesPoolCodeProvider>();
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

			var codeRepository = Substitute.For<ITrueMarkCodeRepository>();
			codeRepository.GetGroupCode(_group.Id, Arg.Any<CancellationToken>()).Returns(_group);
			codeRepository.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(new List<GroupCodeInEdoDocumentNode>()));
			codeRepository.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<TrueMarkResultCodeUsageNode>>(new List<TrueMarkResultCodeUsageNode>()));

			var edoRepository = Substitute.For<IEdoRepository>();
			edoRepository.GetEdoOrganizationsAsync(Arg.Any<CancellationToken>())
				.Returns(new[] { new OrganizationEntity { Id = 1, INN = _sellerInn } });

			var hierarchyService = CreateHierarchyService(codeRepository, edoRepository);

			var codesValidator = Substitute.For<ITrueMarkCodesValidator>();
			codesValidator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(new TrueMarkTaskValidationResult(Array.Empty<TrueMarkCodeValidationResult>()));

			var uowFactory = Substitute.For<IUnitOfWorkFactory>();
			var registrar = new EdoProblemRegistrar(_uow, uowFactory,
				new EdoTaskCustomSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemCustomSource>()),
				new EdoTaskExceptionSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemExceptionSource>()),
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
				codesValidator,
				new ReceiptTrueMarkCodesPool(_uow),
				_poolCodeProvider,
				codeRepository,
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
				codesValidator,
				codesValidator,
				receiptSettings,
				Substitute.For<IEdoOrderContactProvider>(),
				Substitute.For<ISaveCodesService>(),
				Substitute.For<IOrganizationSettings>(),
				codeRepository,
				_bus,
				cancellationService,
				hierarchyService);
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

		private TrueMarkCodeHierarchyService CreateHierarchyService(ITrueMarkCodeRepository codeRepository, IEdoRepository edoRepository)
		{
			var groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
			groupRepository.Data.Add(_group);
			var transportRepository = new GenericRepositoryFixture<TrueMarkTransportCode>();
			transportRepository.Data.Add(_transport);

			return new TrueMarkCodeHierarchyService(
				Substitute.For<ILogger<TrueMarkCodeHierarchyService>>(),
				_uow,
				groupRepository,
				transportRepository,
				new GenericRepositoryFixture<EdoUpdInventPositionCode>(),
				new GenericRepositoryFixture<UpdProductCode>(),
				new GenericRepositoryFixture<FiscalInventPosition>(),
				new GenericRepositoryFixture<TransferOrderTrueMarkCode>(),
				codeRepository,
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

			for(var i = 1; i <= 2; i++)
			{
				var bottle = new TrueMarkIdentificationCode
				{
					Id = i,
					Gtin = "unit-gtin",
					SerialNumber = $"bottle-{i}",
					RawCode = $"bottle-{i}",
					CheckCodeValue = "check"
				};
				_bottles.Add(bottle);
				_group.AddInnerIdentificationCode(bottle);
				task.Items.Add(new EdoTaskItem
				{
					Id = i,
					CustomerEdoTask = task,
					ProductCode = new AutoTrueMarkProductCode { Id = i, SourceCode = bottle }
				});
			}

			return task;
		}
	}
}
