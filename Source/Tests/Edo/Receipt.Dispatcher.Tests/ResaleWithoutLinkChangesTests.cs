using Edo.Common;
using Edo.Common.Services;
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
using Xunit;

namespace Receipt.Dispatcher.Tests
{
	/// <summary>
	/// Перепродажа: код задачи из другого заказа - проблема до назначения итоговых кодов,
	/// занятая упаковка идёт поштучно без изменения связей
	/// </summary>
	public class ResaleWithoutLinkChangesTests
	{
		private const int _otherOrderId = 99;

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly ITrueMarkCodeRepository _repository = Substitute.For<ITrueMarkCodeRepository>();
		private readonly ITrueMarkCodesValidator _codesValidator = Substitute.For<ITrueMarkCodesValidator>();
		private readonly List<TrueMarkResultCodeUsageNode> _resultCodeUsages = new List<TrueMarkResultCodeUsageNode>();
		private readonly TrueMarkTransportCode _transport = new TrueMarkTransportCode { Id = 1000, RawCode = "transport" };
		private readonly List<TrueMarkGroupCode> _groups = new List<TrueMarkGroupCode>();
		private readonly List<TrueMarkIdentificationCode> _bottles = new List<TrueMarkIdentificationCode>();
		private readonly DocumentEdoTask _task;
		private readonly EdoTaskItemTrueMarkStatusProvider _statusProvider;
		private readonly ForResaleDocumentEdoTaskHandler _handler;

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
			var order = new OrderEntityFixture
			{
				Id = 1,
				Contract = new CounterpartyContractEntity { Organization = new OrganizationEntity { INN = "0000000000" } }
			};
			var orderItem = new OrderItemEntityFixture { Id = 1, Order = order, Nomenclature = nomenclature };
			orderItem.SetCount(4);
			orderItem.SetPrice(100);
			order.OrderItems.Add(orderItem);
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
				Substitute.For<ITrueMarkApiClient>(),
				Substitute.For<IEdoRepository>());
			var transportCodeService = new UpdTransportCodeService(Substitute.For<ILogger<UpdTransportCodeService>>(), _uow, hierarchyService);
			var pool = Substitute.For<ITrueMarkCodesPool>();
			var builder = UpdDocumentBuilderFixture.CreateBuilder(
				_uow, pool, _repository, Substitute.For<ITrueMarkCodesPoolCodeProvider>(), transportCodeService);
			var uowFactory = Substitute.For<IUnitOfWorkFactory>();
			var registrar = new EdoProblemRegistrar(_uow, uowFactory,
				new EdoTaskCustomSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemCustomSource>()),
				new EdoTaskExceptionSourcesPersister(uowFactory, Array.Empty<EdoTaskProblemExceptionSource>()),
				Substitute.For<INotificationPublisher<EdoNotificationMessage>>());

			_statusProvider = new EdoTaskItemTrueMarkStatusProviderFactory(Substitute.For<ITrueMarkApiClient>()).Create(_task);

			_handler = new ForResaleDocumentEdoTaskHandler(
				Substitute.For<ILogger<ForResaleDocumentEdoTaskHandler>>(),
				_uow,
				_repository,
				_codesValidator,
				new TransferRequestCreator(Substitute.For<IEdoRepository>()),
				pool,
				builder,
				registrar,
				Substitute.For<IPublishEndpoint>(),
				transportCodeService,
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
			foreach(var item in _task.Items)
			{
				item.ProductCode.ResultCode = item.ProductCode.SourceCode;
				item.ProductCode.SourceCodeStatus = SourceProductCodeStatus.Accepted;
			}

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

		private void AssertLinksKept()
		{
			Assert.All(_groups, g => Assert.Equal(_transport.Id, g.ParentTransportCodeId));
			Assert.All(_groups, g => Assert.All(g.InnerIdentificationCodes, w => Assert.Equal(g.Id, w.ParentGroupCodeId)));
		}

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
