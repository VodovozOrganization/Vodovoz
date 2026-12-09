using Edo.Admin;
using Edo.Admin.Aggregation;
using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Documents;
using Edo.Documents.Services;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using Edo.Problems.Validation;
using Edo.Tender;
using EdoNotifications.Contracts;
using MassTransit;
using NHibernate;
using NHibernate.Criterion;
using Microsoft.Extensions.Logging;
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
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Settings.Edo;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	/// <summary>
	/// Перепродажа и тендер без изменения связей кодов: код задачи из другого заказа, упаковка с бутылкой другого заказа
	/// и агрегатные коды, которые по сверке с ЧЗ нельзя использовать, - проблема
	/// </summary>
	public class ResaleWithoutLinkChangesTests
	{
		private const int _otherOrderId = 99;
		private const string _sellerInn = "0000000000";
		private const string _otherOurOrganizationInn = "1111111111";
		private const string _foreignInn = "9999999999";

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly ITrueMarkCodeRepository _repository = Substitute.For<ITrueMarkCodeRepository>();
		private readonly ITrueMarkCodesValidator _codesValidator = Substitute.For<ITrueMarkCodesValidator>();
		private readonly ITrueMarkApiClient _trueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly ITrueMarkApiClient _itemsTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly List<ProductInstanceStatus> _itemsTrueMarkAnswers = new List<ProductInstanceStatus>();
		private readonly ILogger<ForResaleDocumentEdoTaskHandler> _handlerLogger = Substitute.For<ILogger<ForResaleDocumentEdoTaskHandler>>();
		private readonly OrderItemEntityFixture _orderItem;
		private readonly List<TrueMarkResultCodeUsageNode> _resultCodeUsages = new List<TrueMarkResultCodeUsageNode>();
		private readonly TrueMarkTransportCode _transport = new TrueMarkTransportCode { Id = 1000, RawCode = "transport" };
		private readonly List<TrueMarkGroupCode> _groups = new List<TrueMarkGroupCode>();
		private readonly List<TrueMarkIdentificationCode> _bottles = new List<TrueMarkIdentificationCode>();
		private readonly DocumentEdoTask _task;
		private readonly EdoTaskItemTrueMarkStatusProvider _statusProvider;
		private readonly ForResaleDocumentEdoTaskHandler _handler;
		private readonly TenderEdoTaskHandler _tenderHandler;

		public ResaleWithoutLinkChangesTests()
		{
			var nomenclature = new NomenclatureEntity { Id = 1, IsAccountableInTrueMark = true };
			nomenclature.Gtins.Add(new GtinEntity { Id = 1, GtinNumber = "unit-gtin", Nomenclature = nomenclature });
			nomenclature.GroupGtins.Add(new GroupGtinEntity { Id = 1, GtinNumber = "group-gtin", CodesCount = 2, Nomenclature = nomenclature });
			nomenclature.VatRateVersions.Add(new VatRateVersion
			{
				StartDate = new DateTime(2000, 1, 1),
				VatRate = new VatRate { VatRateValue = 0m }
			});
			var seller = new OrganizationEntity { Id = 1, INN = _sellerInn };
			var order = new OrderEntityFixture
			{
				Id = 1,
				Contract = new CounterpartyContractEntity { Organization = seller }
			};
			_orderItem = new OrderItemEntityFixture { Id = 1, Order = order, Nomenclature = nomenclature };
			_orderItem.SetCount(4);
			_orderItem.SetPrice(100);
			order.OrderItems.Add(_orderItem);
			_task = new DocumentEdoTask { Id = 5, DocumentType = EdoDocumentType.UPD, FormalEdoRequest = new PrimaryEdoRequest { Order = order } };
			UpdDocumentBuilderFixture.PrepareForUpd(_task);

			var groupRepository = new GenericRepositoryFixture<TrueMarkGroupCode>();
			var transportRepository = new GenericRepositoryFixture<TrueMarkTransportCode>();
			transportRepository.Data.Add(_transport);

			for(var i = 0; i < 2; i++)
			{
				var group = new TrueMarkGroupCode { Id = i + 1, GTIN = "group-gtin", SerialNumber = "group-" + i, RawCode = "group-" + i };
				group.AddInnerIdentificationCode(NewBottle());
				group.AddInnerIdentificationCode(NewBottle());
				_transport.AddInnerGroupCode(group);
				_groups.Add(group);
				groupRepository.Data.Add(group);
			}

			foreach(var bottle in _bottles)
			{
				_task.Items.Add(new EdoTaskItem
				{
					Id = bottle.Id,
					CustomerEdoTask = _task,
					ProductCode = new AutoTrueMarkProductCode { Id = bottle.Id, SourceCode = bottle }
				});
			}

			_repository.GetGroupCode(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(call => Task.FromResult(_groups.Single(x => x.Id == (int)call[0])));
			_repository.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(new List<GroupCodeInEdoDocumentNode>()));
			_repository.GetResultCodeUsagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					var codeIds = new HashSet<int>((IEnumerable<int>)call[0]);
					return Task.FromResult<IReadOnlyCollection<TrueMarkResultCodeUsageNode>>(
						_resultCodeUsages.Where(x => codeIds.Contains(x.IdentificationCodeId)).ToList());
				});
			_codesValidator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(new TrueMarkTaskValidationResult(Array.Empty<TrueMarkCodeValidationResult>()));

			var edoRepository = Substitute.For<IEdoRepository>();
			edoRepository.GetEdoOrganizationsAsync(Arg.Any<CancellationToken>())
				.Returns(new[] { seller, new OrganizationEntity { Id = 2, INN = _otherOurOrganizationInn } });
			_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(call => new ProductInstancesInfoResponse { InstanceStatuses = _itemsTrueMarkAnswers.ToList() });
			UseTrueMarkAnswers(Answer(_transport), Answer(_groups[0]), Answer(_groups[1]));

			var hierarchyService = new TrueMarkCodeHierarchyService(
				Substitute.For<ILogger<TrueMarkCodeHierarchyService>>(),
				_uow,
				groupRepository,
				transportRepository,
				new GenericRepositoryFixture<EdoUpdInventPositionCode>(),
				new GenericRepositoryFixture<UpdProductCode>(),
				new GenericRepositoryFixture<FiscalInventPosition>(),
				new GenericRepositoryFixture<TransferOrderTrueMarkCode>(),
				_repository,
				_trueMarkApi,
				edoRepository);
			var transportCodeService = new UpdTransportCodeService(Substitute.For<ILogger<UpdTransportCodeService>>(), _uow, hierarchyService);
			var pool = Substitute.For<ITrueMarkCodesPool>();
			var builder = UpdDocumentBuilderFixture.CreateBuilder(
				_uow, pool, _repository, Substitute.For<ITrueMarkCodesPoolCodeProvider>(), transportCodeService);
			var uowFactory = Substitute.For<IUnitOfWorkFactory>();
			var registrar = new EdoProblemRegistrar(_uow, uowFactory,
				new EdoTaskCustomSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemCustomSource>()),
				new EdoTaskExceptionSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemExceptionSource>()),
				Substitute.For<INotificationPublisher<EdoNotificationMessage>>());

			_statusProvider = new EdoTaskItemTrueMarkStatusProvider(_task, _itemsTrueMarkApi);

			_handler = new ForResaleDocumentEdoTaskHandler(
				_handlerLogger,
				_uow,
				_repository,
				_codesValidator,
				new TransferRequestCreator(edoRepository),
				pool,
				builder,
				registrar,
				Substitute.For<IPublishEndpoint>(),
				transportCodeService,
				hierarchyService);

			_tenderHandler = new TenderEdoTaskHandler(
				Substitute.For<ILogger<TenderEdoTaskHandler>>(),
				_uow,
				new EdoTaskValidator(
					Substitute.For<ILogger<EdoTaskValidator>>(),
					new EdoTaskValidatorsProvider(new EdoTaskValidatorsPersister(uowFactory, Array.Empty<IEdoTaskValidator>())),
					Substitute.For<IServiceProvider>(),
					registrar),
				new EdoTaskItemTrueMarkStatusProviderFactory(_itemsTrueMarkApi),
				registrar,
				_repository,
				_codesValidator,
				new TransferRequestCreator(edoRepository),
				Substitute.For<IPublishEndpoint>(),
				new EdoCancellationService(
					Substitute.For<ILogger<EdoCancellationService>>(),
					_uow,
					Substitute.For<IEdoCancellationValidator>(),
					registrar,
					hierarchyService,
					Substitute.For<IUnitOfWorkOutbox<IBus>>(),
					edoRepository,
					new TrueMarkPassageCheckService(Substitute.For<IEdoSettings>())),
				hierarchyService);
		}

		[Fact]
		public async Task R10_2_R10_15_TaskBottleOfOtherOrder_CodeDuplicated_BeforeResultCodesAndTransfer()
		{
			UseInOtherOrder(_bottles[0]);

			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Equal($"Код {_bottles[0].IdentificationCode} уже использован в заказе {_otherOrderId}", exception.Message);
			Assert.All(_task.Items, x => Assert.Null(x.ProductCode.ResultCode));
			await _codesValidator.DidNotReceive()
				.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>());
			await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
			AssertLinksKept();
		}

		[Fact]
		public async Task R10_2_SeveralBottlesOfOtherOrders_AllInProblemMessage()
		{
			UseInOtherOrder(_bottles[0]);
			UseInOtherOrder(_bottles[3], orderId: null, productCodeId: 7001);

			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Equal(
				$"Код {_bottles[0].IdentificationCode} уже использован в заказе {_otherOrderId}; "
					+ $"Код {_bottles[3].IdentificationCode} уже использован: заказ не определён, строка кода 7001",
				exception.Message);
		}

		[Fact]
		public async Task NoBottlesOfOtherOrders_DocumentWithGroups()
		{
			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			Assert.Equal(2, _task.Upd.InventPositions.SelectMany(x => x.Codes).Count(x => x.GroupCode != null));
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R9_7_BusyGroupAfterTransfer_CodeDuplicated_CodesAndLinksKept()
		{
			UseResultCodes();

			UseInOtherOrder(_bottles[1]);

			var exception = await Assert.ThrowsAsync<CodeDuplicatedException>(
				() => _handler.HandleTransferedForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Equal(
				$"Упаковка {_groups[0].IdentificationCode}: бутылка {_bottles[1].IdentificationCode} использована в заказе {_otherOrderId}",
				exception.Message);
			Assert.Null(_task.Upd);
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
			AssertLinksKept();
		}

		[Fact]
		public async Task R1_4v_UnfitGroup_Conflict_CodesAndLinksKept()
		{
			UseTrueMarkAnswers(
				Answer(_transport),
				Answer(_groups[0], ProductInstanceStatusEnum.Disaggregated),
				Answer(_groups[1]));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains($"{_groups[0].IdentificationCode}: в ЧЗ статус Disaggregated", exception.Message);
			Assert.Null(_task.Upd);
			await AssertNotSavedAndLinksKept();
		}

		[Fact]
		public async Task R1_1a_UnfitPallet_Conflict_CodesAndLinksKept()
		{
			UseTrueMarkAnswers(
				Answer(_transport, ProductInstanceStatusEnum.Retired),
				Answer(_groups[0]),
				Answer(_groups[1]));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains($"{_transport.RawCode}: в ЧЗ статус Retired", exception.Message);
			Assert.Null(_task.Upd);
			await AssertNotSavedAndLinksKept();
		}

		[Fact]
		public async Task R1_1a_UnfitPalletOfBottlesOnly_Conflict_CodesAndLinksKept()
		{
			PutBottlesDirectlyIntoTransport();
			UseTrueMarkAnswers(Answer(_transport, ProductInstanceStatusEnum.Disaggregated));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains($"{_transport.RawCode}: в ЧЗ статус Disaggregated", exception.Message);
			Assert.Null(_task.Upd);
			await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
			Assert.All(_bottles, x => Assert.Equal(_transport.Id, x.ParentTransportCodeId));
		}

		[Fact]
		public async Task R1_1a_UnfitIncompletePallet_Conflict_CodesAndLinksKept()
		{
			_orderItem.SetCount(2);
			UseTrueMarkAnswers(
				Answer(_transport, ProductInstanceStatusEnum.Disaggregated),
				Answer(_groups[0]),
				Answer(_groups[1]));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains(_transport.RawCode, exception.Message);
			await AssertNotSavedAndLinksKept();
		}

		[Fact]
		public async Task R1_5_UnfitGroupAfterTransfer_Conflict_CodesAndLinksKept()
		{
			UseResultCodes();
			UseTrueMarkAnswers(
				Answer(_transport),
				Answer(_groups[0]),
				Answer(_groups[1], ProductInstanceStatusEnum.Disaggregated));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleTransferedForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains($"{_groups[1].IdentificationCode}: в ЧЗ статус Disaggregated", exception.Message);
			Assert.Null(_task.Upd);
			Assert.All(_task.Items, x => Assert.Same(x.ProductCode.SourceCode, x.ProductCode.ResultCode));
			await AssertNotSavedAndLinksKept();
		}

		[Theory]
		[InlineData(null)]
		[InlineData(_foreignInn)]
		public async Task R1_4e_CompletePalletNotWhole_ConflictAfterBuild_CodesAndLinksKept(string transportOwnerInn)
		{
			UseTrueMarkAnswers(
				transportOwnerInn is null ? null : Answer(_transport, ownerInn: transportOwnerInn),
				Answer(_groups[0]),
				Answer(_groups[1]));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains(_transport.RawCode, exception.Message);
			await AssertNotSavedAndLinksKept();
		}

		[Fact]
		public async Task R1_4zh_PalletWithoutAnswerAndReducedQuantity_NoConflict_DetachedBeforeSending()
		{
			_orderItem.SetCount(2);
			UseTrueMarkAnswers(Answer(_groups[0]), Answer(_groups[1]));

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			Assert.Single(_task.Upd.InventPositions.SelectMany(x => x.Codes), x => x.GroupCode != null);
			Assert.All(_groups, x => Assert.Null(x.ParentTransportCodeId));
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R1_4g_IncompleteLivePallet_NoConflict_DetachedBeforeSending()
		{
			_orderItem.SetCount(2);

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			Assert.All(_groups, x => Assert.Null(x.ParentTransportCodeId));
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R2_3_GroupWithoutOwnCodes_Conflict_CodesAndLinksKept()
		{
			var groupAnswer = Answer(_groups[0]);
			groupAnswer.Childs = new[] { "foreign-code" };
			UseTrueMarkAnswers(Answer(_transport), groupAnswer, Answer(_groups[1]));
			_itemsTrueMarkAnswers.AddRange(_groups[0].InnerIdentificationCodes.Select(x => new ProductInstanceStatus
			{
				IdentificationCode = x.IdentificationCode,
				Status = ProductInstanceStatusEnum.Introduced,
				ParentId = "other-group",
				OwnerInn = _sellerInn
			}));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default));

			Assert.Contains(_groups[0].IdentificationCode, exception.Message);
			await AssertNotSavedAndLinksKept();
		}

		[Theory]
		[InlineData(null)]
		[InlineData(_foreignInn)]
		public async Task R1_4b_GroupNotWhole_NoConflict_BottlesIndividually_GroupLinksKept(string groupOwnerInn)
		{
			UseTrueMarkAnswers(
				Answer(_transport),
				groupOwnerInn is null ? null : Answer(_groups[0], ownerInn: groupOwnerInn),
				Answer(_groups[1]));

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			await AssertGroupGoesAsBottles(_groups[0]);
			Assert.True(IsLogged(_groups[0].IdentificationCode, "не идёт целиком"));
		}

		[Fact]
		public async Task Q75_GroupWithReplacedBottle_NotWhole_ResultCodeKept()
		{
			var replacedProductCode = _task.Items.Single(x => x.ProductCode.SourceCode == _bottles[0]).ProductCode;
			var replacement = NewBottle();
			replacedProductCode.ResultCode = replacement;
			replacedProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			var codes = _task.Upd.InventPositions.SelectMany(x => x.Codes).ToList();
			Assert.Same(_groups[1], Assert.Single(codes, x => x.GroupCode != null).GroupCode);
			Assert.Equal(
				new[] { _bottles[1].Id, replacement.Id }.OrderBy(x => x),
				codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.Same(replacement, replacedProductCode.ResultCode);
			Assert.All(_groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
			Assert.False(IsDeleted());
		}

		[Fact]
		public async Task Q79_GroupOnOtherOurOrganization_GoesWhole_LinksKept()
		{
			UseTrueMarkAnswers(Answer(_transport), Answer(_groups[0], ownerInn: _otherOurOrganizationInn), Answer(_groups[1]));

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			Assert.Equal(_groups, _task.Upd.InventPositions.SelectMany(x => x.Codes).Where(x => x.GroupCode != null).Select(x => x.GroupCode));
			Assert.False(IsLogged(_groups[0].IdentificationCode, "не идёт целиком"));
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
			Assert.False(IsDeleted());
			AssertLinksKept();
		}

		[Fact]
		public async Task Q79_CompletePalletOnOtherOurOrganization_NoConflict_PalletKept()
		{
			UseTrueMarkAnswers(Answer(_transport, ownerInn: _otherOurOrganizationInn), Answer(_groups[0]), Answer(_groups[1]));

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			Assert.Equal(_groups, _task.Upd.InventPositions.SelectMany(x => x.Codes).Where(x => x.GroupCode != null).Select(x => x.GroupCode));
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
			Assert.False(IsDeleted());
			AssertLinksKept();
		}

		[Fact]
		public async Task Q79_AggregatesOnOtherOurOrganization_TransferCreated_AfterTransferWhole()
		{
			UseTrueMarkAnswers(
				Answer(_transport, ownerInn: _otherOurOrganizationInn),
				Answer(_groups[0], ownerInn: _otherOurOrganizationInn),
				Answer(_groups[1], ownerInn: _otherOurOrganizationInn));
			UseItemsOwner(_otherOurOrganizationInn);
			UseReadyToSell(false);

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			Assert.Equal(DocumentEdoTaskStage.Transfering, _task.Stage);
			Assert.Null(_task.Upd);
			await _uow.Received(1).SaveAsync(Arg.Any<TransferEdoRequestIteration>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());

			UseTrueMarkAnswers(Answer(_transport), Answer(_groups[0]), Answer(_groups[1]));
			UseItemsOwner(_sellerInn);
			UseReadyToSell(true);

			await _handler.HandleTransferedForResaleFormalDocument(_task, _statusProvider, default);

			Assert.Equal(DocumentEdoTaskStage.Sending, _task.Stage);
			Assert.Equal(_groups, _task.Upd.InventPositions.SelectMany(x => x.Codes).Where(x => x.GroupCode != null).Select(x => x.GroupCode));
			Assert.False(IsDeleted());
			AssertLinksKept();
		}

		[Fact]
		public async Task R5_GroupInActiveDocument_NoConflict_BottlesIndividually_GroupLinksKept()
		{
			_repository.GetGroupCodesInActiveEdoDocumentsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IReadOnlyCollection<GroupCodeInEdoDocumentNode>>(
					new List<GroupCodeInEdoDocumentNode> { new GroupCodeInEdoDocumentNode { GroupCodeId = _groups[0].Id, EdoTaskId = 77 } }));

			await _handler.HandleNewForResaleFormalDocument(_task, _statusProvider, default);

			await AssertGroupGoesAsBottles(_groups[0]);
		}

		[Theory]
		[InlineData(_sellerInn)]
		[InlineData(_otherOurOrganizationInn)]
		public async Task Tender_R1_13_UnfitGroup_Conflict_TransferNotCreated_CodesAndLinksKept(string groupOwnerInn)
		{
			var tenderTask = CreateTenderTask();
			UseTrueMarkAnswers(
				Answer(_transport),
				Answer(_groups[0], ProductInstanceStatusEnum.Disaggregated, groupOwnerInn),
				Answer(_groups[1]));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _tenderHandler.HandleNew(tenderTask.Id, default));

			Assert.Contains($"{_groups[0].IdentificationCode}: в ЧЗ статус Disaggregated", exception.Message);
			await AssertTransferNotCreated(tenderTask);
			await AssertNotSavedAndLinksKept();
		}

		[Fact]
		public async Task Tender_R2_3_GroupWithoutOwnCodes_Conflict_TransferNotCreated_CodesAndLinksKept()
		{
			var tenderTask = CreateTenderTask();
			var groupAnswer = Answer(_groups[0]);
			groupAnswer.Childs = new[] { "foreign-code" };
			UseTrueMarkAnswers(Answer(_transport), groupAnswer, Answer(_groups[1]));

			var exception = await Assert.ThrowsAsync<TrueMarkAggregateCodeConflictException>(
				() => _tenderHandler.HandleNew(tenderTask.Id, default));

			Assert.Contains(_groups[0].IdentificationCode, exception.Message);
			await AssertTransferNotCreated(tenderTask);
			await AssertNotSavedAndLinksKept();
		}

		[Theory]
		[InlineData(_sellerInn)]
		[InlineData(_otherOurOrganizationInn)]
		public async Task Tender_R1_14_AggregateCodesAlive_TransferCreated(string groupOwnerInn)
		{
			var tenderTask = CreateTenderTask();
			UseTrueMarkAnswers(Answer(_transport), Answer(_groups[0], ownerInn: groupOwnerInn), Answer(_groups[1]));

			await _tenderHandler.HandleNew(tenderTask.Id, default);

			await AssertTransferCreated(tenderTask);
		}

		[Fact]
		public async Task Tender_PalletWithoutComposition_NoConflict_TransferCreated()
		{
			var tenderTask = CreateTenderTask();
			var transportAnswer = Answer(_transport);
			transportAnswer.Childs = Array.Empty<string>();
			UseTrueMarkAnswers(transportAnswer, Answer(_groups[0]), Answer(_groups[1]));

			await _tenderHandler.HandleNew(tenderTask.Id, default);

			await AssertTransferCreated(tenderTask);
		}

		[Fact]
		public async Task Tender_ResultCodesAssigned_AggregateCodesOverSourceCodesNotReconciled_TransferCreated()
		{
			var tenderTask = CreateTenderTask();
			var groupItems = tenderTask.Items.Where(x => x.ProductCode.SourceCode.ParentGroupCodeId == _groups[0].Id).ToList();

			foreach(var item in groupItems)
			{
				item.ProductCode.ResultCode = NewBottle();
				item.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Changed;
				_itemsTrueMarkAnswers.Add(new ProductInstanceStatus
				{
					IdentificationCode = item.ProductCode.ResultCode.IdentificationCode,
					Status = ProductInstanceStatusEnum.Introduced,
					OwnerInn = _otherOurOrganizationInn
				});
			}

			UseTrueMarkAnswers(
				Answer(_transport),
				Answer(_groups[0], ProductInstanceStatusEnum.Disaggregated),
				Answer(_groups[1]));

			await _tenderHandler.HandleNew(tenderTask.Id, default);

			await AssertTransferCreated(tenderTask);
		}

		[Fact]
		public async Task Tender_R1_16_WithoutTransfer_NotReconciled_Sending()
		{
			var tenderTask = CreateTenderTask(readyToSell: true);
			UseTrueMarkAnswers(
				Answer(_transport),
				Answer(_groups[0], ProductInstanceStatusEnum.Disaggregated),
				Answer(_groups[1]));

			await _tenderHandler.HandleNew(tenderTask.Id, default);

			Assert.Equal(TenderEdoTaskStage.Sending, tenderTask.Stage);
			await _trueMarkApi.DidNotReceive().GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
		}

		private async Task AssertTransferCreated(TenderEdoTask tenderTask)
		{
			Assert.Equal(TenderEdoTaskStage.Transfering, tenderTask.Stage);
			await _uow.Received(1).SaveAsync(Arg.Any<TransferEdoRequestIteration>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
			Assert.False(IsDeleted());
			AssertLinksKept();
		}

		private async Task AssertTransferNotCreated(TenderEdoTask tenderTask)
		{
			Assert.Equal(TenderEdoTaskStage.New, tenderTask.Stage);
			await _uow.DidNotReceive().SaveAsync(Arg.Any<TransferEdoRequestIteration>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
		}

		private async Task AssertGroupGoesAsBottles(TrueMarkGroupCode group)
		{
			var codes = _task.Upd.InventPositions.SelectMany(x => x.Codes).ToList();
			Assert.DoesNotContain(codes, x => x.GroupCode == group);
			Assert.Single(codes, x => x.GroupCode != null);
			Assert.Equal(
				group.InnerIdentificationCodes.Select(x => x.Id).OrderBy(x => x),
				codes.Where(x => x.IndividualCode != null).Select(x => x.IndividualCode.Id).OrderBy(x => x));
			Assert.All(_groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
			// Паллета в документе не полная и снимается перед отправкой
			Assert.All(_groups, g => Assert.Null(g.ParentTransportCodeId));
			Assert.False(IsDeleted());
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
		}

		private async Task AssertNotSavedAndLinksKept()
		{
			await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
			Assert.False(IsDeleted());
			AssertLinksKept();
		}

		private void AssertLinksKept()
		{
			Assert.All(_groups, g => Assert.Equal(_transport.Id, g.ParentTransportCodeId));
			Assert.All(_groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
		}

		private bool IsDeleted() =>
			_uow.ReceivedCalls().Any(x => x.GetMethodInfo().Name == nameof(IUnitOfWork.DeleteAsync));

		private bool IsLogged(string aggregateCode, string decision) =>
			_handlerLogger.ReceivedCalls()
				.Where(x => x.GetMethodInfo().Name == nameof(ILogger.Log))
				.Select(x => x.GetArguments()[2]?.ToString() ?? string.Empty)
				.Any(x => x.Contains(aggregateCode) && x.Contains(decision));

		/// <summary>
		/// Ответ ЧЗ по бутылкам задачи: все в обороте у владельца
		/// </summary>
		private void UseItemsOwner(string ownerInn)
		{
			_itemsTrueMarkAnswers.Clear();
			_itemsTrueMarkAnswers.AddRange(_bottles.Select(x => new ProductInstanceStatus
			{
				IdentificationCode = x.IdentificationCode,
				Status = ProductInstanceStatusEnum.Introduced,
				OwnerInn = ownerInn
			}));
		}

		private void UseReadyToSell(bool readyToSell) =>
			_codesValidator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(new TrueMarkTaskValidationResult(new[] { new TrueMarkCodeValidationResult { IsValid = true, ReadyToSell = readyToSell } }));

		private void UseResultCodes()
		{
			foreach(var item in _task.Items)
			{
				item.ProductCode.ResultCode = item.ProductCode.SourceCode;
				item.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
			}
		}

		/// <summary>
		/// Задача тендера на те же коды, коды в ЧЗ на другой нашей организации
		/// </summary>
		private TenderEdoTask CreateTenderTask(bool readyToSell = false)
		{
			var order = new OrderEntityFixture
			{
				Id = 2,
				Contract = new CounterpartyContractEntity { Organization = new OrganizationEntity { INN = _sellerInn } }
			};
			order.SetClient(new CounterpartyEntity { ReasonForLeaving = ReasonForLeaving.Tender });
			var orderItem = new OrderItemEntityFixture { Id = 2, Order = order, Nomenclature = _orderItem.Nomenclature };
			orderItem.SetCount(4);
			orderItem.SetPrice(100);
			order.OrderItems.Add(orderItem);

			var tenderTask = new TenderEdoTask
			{
				Id = 6,
				Stage = TenderEdoTaskStage.New,
				Problems = new ObservableList<EdoTaskProblem>(),
				FormalEdoRequest = new PrimaryEdoRequest { Id = 21, Order = order }
			};

			foreach(var bottle in _bottles)
			{
				tenderTask.Items.Add(new EdoTaskItem
				{
					Id = 100 + bottle.Id,
					CustomerEdoTask = tenderTask,
					ProductCode = new AutoTrueMarkProductCode { Id = 100 + bottle.Id, SourceCode = bottle }
				});
			}

			_itemsTrueMarkAnswers.AddRange(_bottles.Select(x => new ProductInstanceStatus
			{
				IdentificationCode = x.IdentificationCode,
				Status = ProductInstanceStatusEnum.Introduced,
				OwnerInn = _otherOurOrganizationInn
			}));
			_codesValidator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(new TrueMarkTaskValidationResult(new[] { new TrueMarkCodeValidationResult { ReadyToSell = readyToSell } }));
			_uow.Session.GetAsync<TenderEdoTask>(tenderTask.Id, Arg.Any<CancellationToken>()).Returns(tenderTask);
			UsePreload<TrueMarkProductCode>();
			UsePreload<EdoTaskItem>();

			return tenderTask;
		}

		private void UsePreload<T>() where T : class
		{
			var query = Substitute.For<IQueryOver<T, T>, ISupportSelectModeQueryOver<T, T>>();
			query.ReturnsForAll<IQueryOver<T, T>>(query);
			query.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<T>());
			_uow.Session.QueryOver<T>().Returns(query);
		}

		/// <summary>
		/// Бутылки лежат прямо в транспортном коде, групповых кодов нет
		/// </summary>
		private void PutBottlesDirectlyIntoTransport()
		{
			foreach(var group in _groups)
			{
				_transport.RemoveCode(group);

				foreach(var bottle in group.InnerIdentificationCodes.ToList())
				{
					group.RemoveCode(bottle);
					_transport.AddInnerIdentificationCode(bottle);
				}
			}
		}

		/// <summary>
		/// Подменённый ответ ЧЗ по агрегатным кодам, null - строки нет
		/// </summary>
		private void UseTrueMarkAnswers(params ProductInstanceStatus[] answers) =>
			_trueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { InstanceStatuses = answers.Where(x => x != null).ToList() });

		/// <summary>
		/// Строка ответа ЧЗ с составом по текущим связям в нашей базе
		/// </summary>
		private static ProductInstanceStatus Answer(
			TrueMarkAnyCode code,
			ProductInstanceStatusEnum status = ProductInstanceStatusEnum.Introduced,
			string ownerInn = _sellerInn) =>
			new ProductInstanceStatus
			{
				IdentificationCode = TrueMarkAggregateCodeReconciliation.GetTrueMarkCode(code),
				Status = status,
				Childs = code.GetInnerCodes().Select(TrueMarkAggregateCodeReconciliation.GetTrueMarkCode).ToList(),
				OwnerInn = ownerInn
			};

		private void UseInOtherOrder(TrueMarkIdentificationCode code, int? orderId = _otherOrderId, int? productCodeId = null) =>
			_resultCodeUsages.Add(new TrueMarkResultCodeUsageNode
			{
				IdentificationCodeId = code.Id,
				ProductCodeId = productCodeId ?? 5000 + code.Id,
				OrderId = orderId
			});

		private TrueMarkIdentificationCode NewBottle()
		{
			var bottle = new TrueMarkIdentificationCode
			{
				Id = _bottles.Count + 1,
				Gtin = "unit-gtin",
				SerialNumber = "bottle-" + _bottles.Count,
				RawCode = "bottle-" + _bottles.Count,
				CheckCodeValue = "check"
			};
			_bottles.Add(bottle);
			return bottle;
		}
	}
}
