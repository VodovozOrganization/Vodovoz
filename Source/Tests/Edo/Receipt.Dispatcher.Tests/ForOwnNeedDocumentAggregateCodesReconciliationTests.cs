using Edo.Common;
using Edo.Common.Aggregation;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Documents;
using Edo.Documents.Services;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using EdoNotifications.Contracts;
using MassTransit;
using Microsoft.Extensions.Logging;
using Notifications.Infrastructure;
using NSubstitute;
using QS.DomainModel.UoW;
using Receipt.Dispatcher.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TrueMark.Codes.Pool;
using TrueMark.Contracts;
using TrueMark.Contracts.Responses;
using TrueMarkApi.Client;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	public class ForOwnNeedDocumentAggregateCodesReconciliationTests
	{
		private const string _sellerInn = "0000000000";

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly IUpdDocumentBuilder _builder = Substitute.For<IUpdDocumentBuilder>();
		private readonly ITrueMarkCodesValidator _validator = Substitute.For<ITrueMarkCodesValidator>();
		private readonly IUpdTransportCodeService _transportCodeService = Substitute.For<IUpdTransportCodeService>();
		private readonly ITrueMarkCodeHierarchyService _hierarchyService = Substitute.For<ITrueMarkCodeHierarchyService>();
		private readonly IPublishEndpoint _publishEndpoint = Substitute.For<IPublishEndpoint>();
		private readonly ITrueMarkCodesPool _pool = Substitute.For<ITrueMarkCodesPool>();
		private readonly ITrueMarkApiClient _itemsTrueMarkApi = Substitute.For<ITrueMarkApiClient>();
		private readonly List<IReadOnlyCollection<int>> _buildExcludedGroupCodeIds = new List<IReadOnlyCollection<int>>();
		private readonly TrueMarkGroupCode _group = new TrueMarkGroupCode { Id = 1, GTIN = "group-gtin", SerialNumber = "group-1" };
		private readonly DocumentEdoTask _task;
		private readonly EdoTaskItemTrueMarkStatusProvider _statusProvider;
		private readonly ForOwnNeedDocumentEdoTaskHandler _handler;

		public ForOwnNeedDocumentAggregateCodesReconciliationTests()
		{
			var order = new OrderEntityFixture
			{
				Id = 1,
				Contract = new CounterpartyContractEntity { Organization = new OrganizationEntity { INN = _sellerInn } }
			};
			_group.AddInnerIdentificationCode(new TrueMarkIdentificationCode { Id = 2, Gtin = "unit-gtin", SerialNumber = "bottle" });
			_task = new DocumentEdoTask { Id = 10, DocumentType = EdoDocumentType.UPD, FormalEdoRequest = new PrimaryEdoRequest { Order = order } };
			UpdDocumentBuilderFixture.PrepareForUpd(_task);
			_itemsTrueMarkApi.GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
				.Returns(new ProductInstancesInfoResponse { InstanceStatuses = new List<ProductInstanceStatus>() });
			_statusProvider = new EdoTaskItemTrueMarkStatusProvider(_task, _itemsTrueMarkApi);

			_validator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(ValidResult());

			_builder
				.When(x => x.BuildForOwnNeedUpdDocumentAsync(_task, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()))
				.Do(call =>
				{
					var excludedGroupCodeIds = call.ArgAt<IReadOnlyCollection<int>>(1).ToList();
					_buildExcludedGroupCodeIds.Add(excludedGroupCodeIds);

					if(_task.Upd == null)
					{
						_task.Upd = CreateUpd(isGroupWhole: !excludedGroupCodeIds.Contains(_group.Id));
					}
				});

			_hierarchyService.GetAggregateCodesContaining(Arg.Any<IUnitOfWork>(), Arg.Any<IEnumerable<TrueMarkIdentificationCode>>())
				.Returns(new TrueMarkAnyCode[] { _group });

			var uowFactory = Substitute.For<IUnitOfWorkFactory>();
			var registrar = new EdoProblemRegistrar(_uow, uowFactory,
				new EdoTaskCustomSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemCustomSource>()),
				new EdoTaskExceptionSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemExceptionSource>()),
				Substitute.For<INotificationPublisher<EdoNotificationMessage>>());

			_handler = new ForOwnNeedDocumentEdoTaskHandler(
				_uow,
				Substitute.For<ILogger<ForOwnNeedDocumentEdoTaskHandler>>(),
				_validator,
				new TransferRequestCreator(Substitute.For<IEdoRepository>()),
				_pool,
				Substitute.For<ITrueMarkCodesPoolCodeProvider>(),
				_builder,
				registrar,
				_publishEndpoint,
				_transportCodeService,
				_hierarchyService);
		}

		[Fact]
		public async Task R1_4a_UnfitGroup_DeletedBeforeFirstBuild_OneBuild()
		{
			UseReconciliation(Unfit());
			UseApplyResult();

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Empty(Assert.Single(_buildExcludedGroupCodeIds));
			await _hierarchyService.Received(1).ReconcileAggregateCodesAsync(
				Arg.Any<IEnumerable<TrueMarkAnyCode>>(),
				Arg.Any<IDictionary<string, EdoTaskItemTrueMarkStatus>>(),
				Arg.Any<CancellationToken>());
			Assert.Equal(1, PublishedCount<OrderDocumentSendEvent>());
		}

		[Fact]
		public async Task R5_UnfitGroupInActiveDocument_ExcludedBeforeFirstBuild_OneBuild()
		{
			UseReconciliation(Unfit());
			UseApplyResult(excludedGroupCodeIds: new[] { _group.Id });

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Equal(new[] { _group.Id }, Assert.Single(_buildExcludedGroupCodeIds));
			Assert.Equal(1, PublishedCount<OrderDocumentSendEvent>());
		}

		[Theory]
		[InlineData(5, true)]
		[InlineData(6, false)]
		public async Task ReconciliationBeforeBuild_DoesNotSpendAttempts(int invalidBottlesValidations, bool isSent)
		{
			var item = AddItemWithGroupBottle();
			UseInvalidBottlesValidations(item, invalidBottlesValidations);
			UseReconciliation(Unfit());
			UseApplyResult();

			if(isSent)
			{
				await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);
			}
			else
			{
				await Assert.ThrowsAsync<InvalidOperationException>(
					() => _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default));
			}

			Assert.Equal(6, _buildExcludedGroupCodeIds.Count);
			Assert.Equal(isSent ? 1 : 0, PublishedCount<OrderDocumentSendEvent>());
			await _hierarchyService.Received(1).ReconcileAggregateCodesAsync(
				Arg.Any<IEnumerable<TrueMarkAnyCode>>(),
				Arg.Any<IDictionary<string, EdoTaskItemTrueMarkStatus>>(),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task ReconciliationBeforeFirstBuild_OncePerProcessing()
		{
			var item = AddItemWithGroupBottle();
			UseInvalidBottlesValidations(item, 1);
			UseReconciliation(Unfit());
			UseApplyResult();
			var calls = new List<string>();
			_hierarchyService
				.When(x => x.ApplyAggregateCodesReconciliationAsync(
					_uow, Arg.Any<IEnumerable<TrueMarkAggregateCodeReconciliation>>(), _task.Id, Arg.Any<int?>(), Arg.Any<CancellationToken>()))
				.Do(call => calls.Add("apply"));
			_builder
				.When(x => x.BuildForOwnNeedUpdDocumentAsync(_task, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()))
				.Do(call => calls.Add("build"));

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Equal(new[] { "apply", "build", "build" }, calls);
			await _hierarchyService.Received(1).ApplyAggregateCodesReconciliationAsync(
				_uow, Arg.Any<IEnumerable<TrueMarkAggregateCodeReconciliation>>(), _task.Id, Arg.Any<int?>(), Arg.Any<CancellationToken>());
			await _itemsTrueMarkApi.Received(1).GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public async Task ReconciliationCandidates_ResultCodeIfAssignedOtherwiseSourceCode(bool afterTransfer)
		{
			var poolCode = new TrueMarkIdentificationCode { Id = 100, Gtin = "unit-gtin", SerialNumber = "pool", CheckCodeValue = "check" };
			var scannedCode = new TrueMarkIdentificationCode { Id = 101, Gtin = "unit-gtin", SerialNumber = "scanned" };
			_task.Items.Add(new EdoTaskItem
			{
				CustomerEdoTask = _task,
				ProductCode = new AutoTrueMarkProductCode
				{
					SourceCode = _group.InnerIdentificationCodes.Single(),
					ResultCode = poolCode,
					SourceCodeStatus = SourceProductCodeStatus.Changed
				}
			});
			_task.Items.Add(new EdoTaskItem { CustomerEdoTask = _task, ProductCode = new AutoTrueMarkProductCode { SourceCode = scannedCode } });
			_statusProvider.ClearCache();
			UseReconciliation(Fit());
			UseApplyResult();

			if(afterTransfer)
			{
				_task.Upd = CreateUpd(isGroupWhole: false);
				_task.Stage = DocumentEdoTaskStage.Transfering;
				await _handler.HandleTransferedForOwnNeedsFormalDocument(_task, _statusProvider, default);
			}
			else
			{
				await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);
			}

			_hierarchyService.Received(1).GetAggregateCodesContaining(
				_uow,
				Arg.Is<IEnumerable<TrueMarkIdentificationCode>>(x => x.SequenceEqual(new[] { poolCode, scannedCode })));
		}

		[Fact]
		public async Task WithoutAggregateCodes_NoExtraTrueMarkRequest()
		{
			AddItemWithGroupBottle();
			_hierarchyService.GetAggregateCodesContaining(Arg.Any<IUnitOfWork>(), Arg.Any<IEnumerable<TrueMarkIdentificationCode>>())
				.Returns(Array.Empty<TrueMarkAnyCode>());

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Single(_buildExcludedGroupCodeIds);
			await _itemsTrueMarkApi.DidNotReceive().GetProductInstanceInfoAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
			await _hierarchyService.DidNotReceive().ReconcileAggregateCodesAsync(
				Arg.Any<IEnumerable<TrueMarkAnyCode>>(),
				Arg.Any<IDictionary<string, EdoTaskItemTrueMarkStatus>>(),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task StaleUpdOnFirstProcessing_AffectedByDecision_DroppedBeforeFirstBuild()
		{
			var staleUpd = CreateUpd(isGroupWhole: true);
			_task.Upd = staleUpd;
			UseReconciliation(Unfit());
			UseApplyResult();

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.NotNull(_task.Upd);
			Assert.NotSame(staleUpd, _task.Upd);
			Assert.Single(_buildExcludedGroupCodeIds);
			Assert.Equal(1, PublishedCount<OrderDocumentSendEvent>());
		}

		[Fact]
		public async Task StaleUpdOnFirstProcessing_NotAffectedByDecision_Kept()
		{
			var upd = CreateUpd(isGroupWhole: true);
			_task.Upd = upd;
			UseReconciliation(Fit());
			UseApplyResult();

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Same(upd, _task.Upd);
			Assert.Single(_buildExcludedGroupCodeIds);
		}

		[Fact]
		public async Task R1_4d_PalletExcludedFromDocument_RootDetachedBeforeSending_WithoutRebuild()
		{
			UseReconciliation(Fit());
			UseApplyResult(rootTransportCodeIdsToDetach: new[] { 100 });

			await _handler.HandleNewForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Single(_buildExcludedGroupCodeIds);
			await _transportCodeService.Received(1).DetachIncompleteTransportCodesAsync(
				_task, Arg.Is<IReadOnlyCollection<int>>(x => x.SequenceEqual(new[] { 100 })), Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R1_5_AfterTransfer_NewDecisionAffectsUpd_TaskReturnsToFirstProcessing()
		{
			_task.Upd = CreateUpd(isGroupWhole: true);
			_task.Stage = DocumentEdoTaskStage.Transfering;
			_task.Status = EdoTaskStatus.InProgress;
			UseReconciliation(Unfit());
			UseApplyResult();

			await _handler.HandleTransferedForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Null(_task.Upd);
			Assert.Equal(DocumentEdoTaskStage.New, _task.Stage);
			Assert.Equal(EdoTaskStatus.New, _task.Status);
			Assert.Empty(_buildExcludedGroupCodeIds);
			Assert.Equal(_task.Id, Assert.Single(Published<DocumentTaskCreatedEvent>()).Id);
			await _transportCodeService.DidNotReceive().DetachIncompleteTransportCodesAsync(
				Arg.Any<DocumentEdoTask>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>());
			await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task R1_5_AfterTransfer_UnfitWholePallet_TaskReturnsToFirstProcessing()
		{
			var pallet = UseUnfitPalletOverGroup();
			_transportCodeService.GetCompleteRootTransportCodeIds(_task).Returns(new[] { pallet.Id });

			await _handler.HandleTransferedForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Null(_task.Upd);
			Assert.Equal(DocumentEdoTaskStage.New, _task.Stage);
			Assert.Equal(EdoTaskStatus.New, _task.Status);
			Assert.Equal(_task.Id, Assert.Single(Published<DocumentTaskCreatedEvent>()).Id);
			await _transportCodeService.DidNotReceive().DetachIncompleteTransportCodesAsync(
				Arg.Any<DocumentEdoTask>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task AfterTransfer_UnfitPalletNotWholeInUpd_DocumentSent()
		{
			UseUnfitPalletOverGroup();
			_transportCodeService.GetCompleteRootTransportCodeIds(_task).Returns(Array.Empty<int>());

			await _handler.HandleTransferedForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.NotNull(_task.Upd);
			Assert.Equal(DocumentEdoTaskStage.Sending, _task.Stage);
			Assert.Empty(Published<DocumentTaskCreatedEvent>());
			Assert.Equal(1, PublishedCount<OrderDocumentSendEvent>());
		}

		[Fact]
		public async Task AfterTransfer_PartialGroupDeleted_TaskNotReturned_PoolCodesKept()
		{
			var poolCode = new TrueMarkIdentificationCode { Id = 100, Gtin = "unit-gtin", SerialNumber = "pool", CheckCodeValue = "check" };
			var productCode = new AutoTrueMarkProductCode
			{
				SourceCode = _group.InnerIdentificationCodes.Single(),
				ResultCode = poolCode,
				SourceCodeStatus = SourceProductCodeStatus.Changed
			};
			_task.Items.Add(new EdoTaskItem { CustomerEdoTask = _task, ProductCode = productCode });
			_statusProvider.ClearCache();
			_task.Upd = CreateUpd(isGroupWhole: false);
			_task.Stage = DocumentEdoTaskStage.Transfering;
			UseReconciliation(Unfit());
			UseApplyResult();

			await _handler.HandleTransferedForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.Equal(DocumentEdoTaskStage.Sending, _task.Stage);
			Assert.Same(poolCode, productCode.ResultCode);
			Assert.Empty(Published<DocumentTaskCreatedEvent>());
			Assert.Equal(1, PublishedCount<OrderDocumentSendEvent>());
			await _pool.DidNotReceive().PutCodeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task AfterTransfer_NoNewDecision_DocumentSentWithRootsToDetach()
		{
			_task.Upd = CreateUpd(isGroupWhole: true);
			_task.Stage = DocumentEdoTaskStage.Transfering;
			UseReconciliation(Fit());
			UseApplyResult(rootTransportCodeIdsToDetach: new[] { 100 });

			await _handler.HandleTransferedForOwnNeedsFormalDocument(_task, _statusProvider, default);

			Assert.NotNull(_task.Upd);
			Assert.Equal(DocumentEdoTaskStage.Sending, _task.Stage);
			await _transportCodeService.Received(1).DetachIncompleteTransportCodesAsync(
				_task, Arg.Is<IReadOnlyCollection<int>>(x => x.SequenceEqual(new[] { 100 })), Arg.Any<CancellationToken>());
			Assert.Equal(1, PublishedCount<OrderDocumentSendEvent>());
		}

		/// <summary>
		/// Задача после переноса, упаковка целиком в собранном документе и пригодна, паллета над ней по ЧЗ расформирована
		/// </summary>
		private TrueMarkTransportCode UseUnfitPalletOverGroup()
		{
			var pallet = new TrueMarkTransportCode { Id = 100, RawCode = "pallet" };
			pallet.AddInnerGroupCode(_group);
			_task.Upd = CreateUpd(isGroupWhole: true);
			_task.Stage = DocumentEdoTaskStage.Transfering;
			_task.Status = EdoTaskStatus.InProgress;
			_hierarchyService.GetParentGroupCode(Arg.Any<IUnitOfWork>(), Arg.Any<TrueMarkAnyCode>()).Returns(pallet);
			_hierarchyService.ReconcileAggregateCodesAsync(
					Arg.Any<IEnumerable<TrueMarkAnyCode>>(),
					Arg.Any<IDictionary<string, EdoTaskItemTrueMarkStatus>>(),
					Arg.Any<CancellationToken>())
				.Returns(new[]
				{
					Fit(),
					TrueMarkAggregateCodeReconciliation.Create(
						pallet,
						new Dictionary<string, ProductInstanceStatus>
						{
							[pallet.RawCode] = new ProductInstanceStatus
							{
								IdentificationCode = pallet.RawCode,
								Status = ProductInstanceStatusEnum.Disaggregated,
								Childs = new List<string> { _group.IdentificationCode },
								OwnerInn = _sellerInn
							}
						},
						new Dictionary<string, EdoTaskItemTrueMarkStatus>(),
						new[] { _sellerInn })
				});
			UseApplyResult();

			return pallet;
		}

		/// <summary>
		/// Строка задачи с бутылкой упаковки, провайдер статусов видит её код
		/// </summary>
		private EdoTaskItem AddItemWithGroupBottle()
		{
			var item = new EdoTaskItem
			{
				CustomerEdoTask = _task,
				ProductCode = new AutoTrueMarkProductCode { SourceCode = _group.InnerIdentificationCodes.Single() }
			};
			_task.Items.Add(item);
			_statusProvider.ClearCache();

			return item;
		}

		/// <summary>
		/// Первые проверки бутылок невалидны, затем валидны. Невалидный код связан с упаковкой: замена идёт без запроса GTIN
		/// </summary>
		private void UseInvalidBottlesValidations(EdoTaskItem item, int invalidValidationsCount)
		{
			var validationsCount = 0;

			_validator.ValidateAsync(Arg.Any<OrderEdoTask>(), Arg.Any<EdoTaskItemTrueMarkStatusProvider>(), Arg.Any<CancellationToken>())
				.Returns(call =>
				{
					if(++validationsCount > invalidValidationsCount)
					{
						return ValidResult();
					}

					item.ProductCode.ResultCode = _group.InnerIdentificationCodes.Single();

					return new TrueMarkTaskValidationResult(new[]
					{
						new TrueMarkCodeValidationResult { EdoTaskItem = item, IsValid = false, ReadyToSell = false }
					});
				});
		}

		private IReadOnlyList<TMessage> Published<TMessage>() =>
			_publishEndpoint.ReceivedCalls()
				.Where(x => x.GetMethodInfo().Name == nameof(IPublishEndpoint.Publish))
				.Select(x => x.GetArguments()[0])
				.OfType<TMessage>()
				.ToList();

		private int PublishedCount<TMessage>() => Published<TMessage>().Count;

		private void UseReconciliation(TrueMarkAggregateCodeReconciliation reconciliation) =>
			_hierarchyService.ReconcileAggregateCodesAsync(
					Arg.Any<IEnumerable<TrueMarkAnyCode>>(),
					Arg.Any<IDictionary<string, EdoTaskItemTrueMarkStatus>>(),
					Arg.Any<CancellationToken>())
				.Returns(call => call.ArgAt<IEnumerable<TrueMarkAnyCode>>(0).Any()
					? new[] { reconciliation }
					: Array.Empty<TrueMarkAggregateCodeReconciliation>());

		private void UseApplyResult(int[] excludedGroupCodeIds = null, int[] rootTransportCodeIdsToDetach = null) =>
			_hierarchyService.ApplyAggregateCodesReconciliationAsync(
					_uow, Arg.Any<IEnumerable<TrueMarkAggregateCodeReconciliation>>(), _task.Id, Arg.Any<int?>(), Arg.Any<CancellationToken>())
				.Returns(new TrueMarkAggregateCodesReconciliationApplyResult(
					excludedGroupCodeIds ?? new int[0],
					rootTransportCodeIdsToDetach ?? new int[0]));

		private static TrueMarkTaskValidationResult ValidResult() =>
			new TrueMarkTaskValidationResult(Array.Empty<TrueMarkCodeValidationResult>());

		private TrueMarkAggregateCodeReconciliation Unfit() => Reconcile(ProductInstanceStatusEnum.Disaggregated);

		private TrueMarkAggregateCodeReconciliation Fit() => Reconcile(ProductInstanceStatusEnum.Introduced);

		private TrueMarkAggregateCodeReconciliation Reconcile(ProductInstanceStatusEnum status) =>
			TrueMarkAggregateCodeReconciliation.Create(
				_group,
				new Dictionary<string, ProductInstanceStatus>
				{
					[_group.IdentificationCode] = new ProductInstanceStatus
					{
						IdentificationCode = _group.IdentificationCode,
						Status = status,
						Childs = _group.InnerIdentificationCodes.Select(x => x.IdentificationCode).ToList(),
						OwnerInn = _sellerInn
					}
				},
				new Dictionary<string, EdoTaskItemTrueMarkStatus>(),
				new[] { _sellerInn });

		private EdoUpdDocument CreateUpd(bool isGroupWhole)
		{
			var position = new UpdInventPosition();
			position.Codes.Add(isGroupWhole
				? new UpdProductCode { GroupCode = _group, Quantity = 1 }
				: new UpdProductCode { IndividualCode = _group.InnerIdentificationCodes.Single(), Quantity = 1 });

			var upd = new EdoUpdDocument();
			upd.InventPositions.Add(position);

			return upd;
		}
	}
}
