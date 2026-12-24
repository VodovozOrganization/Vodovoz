using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Edo.Admin;
using Edo.Admin.Consumers;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using MassTransit;
using Microsoft.Extensions.Logging;
using NSubstitute;
using QS.Extensions.Observable.Collections.List;
using QS.DomainModel.UoW;
using TransactionalOutbox.MassTransit;
using TrueMark.Codes.Pool;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.Upd;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Settings.Edo;
using Xunit;

namespace EdoServices.Tests
{
	public class EdoCancellationServiceAggregateCodesTests
	{
		private const int _taskId = 5;
		private const int _orderId = 10;
		private const int _orderDocumentId = 20;

		private static readonly DateTime _storageStartDate = new DateTime(2026, 10, 22);
		private static readonly DateTime _beforeStorageStart = _storageStartDate.AddDays(-1);
		private static readonly DateTime _afterStorageStart = _storageStartDate.AddDays(1);

		private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
		private readonly ITrueMarkCodeHierarchyService _trueMarkCodeService = Substitute.For<ITrueMarkCodeHierarchyService>();
		private readonly IEdoRepository _edoRepository = Substitute.For<IEdoRepository>();
		private readonly ILogger<EdoCancellationService> _logger = Substitute.For<ILogger<EdoCancellationService>>();
		private readonly EdoCancellationService _service;

		public EdoCancellationServiceAggregateCodesTests()
		{
			var uowFactory = Substitute.For<IUnitOfWorkFactory>();
			var validator = Substitute.For<IEdoCancellationValidator>();
			validator.CanCancelEdoTask(Arg.Any<EdoTask>()).Returns(true);

			var problemRegistrar = Substitute.For<EdoProblemRegistrar>(
				_uow,
				uowFactory,
				Substitute.For<EdoTaskCustomSourcesPersister>(uowFactory, Enumerable.Empty<EdoTaskProblemCustomSource>()),
				Substitute.For<EdoTaskExceptionSourcesPersister>(uowFactory, Enumerable.Empty<EdoTaskProblemExceptionSource>()),
				Substitute.For<Notifications.Infrastructure.INotificationPublisher<EdoNotifications.Contracts.EdoNotificationMessage>>());

			var edoSettings = Substitute.For<IEdoSettings>();
			edoSettings.TrueMarkTraceabilityStatusStorageStartDate.Returns(_storageStartDate);

			_service = new EdoCancellationService(
				_logger,
				_uow,
				validator,
				problemRegistrar,
				_trueMarkCodeService,
				Substitute.For<IUnitOfWorkOutbox<IBus>>(),
				_edoRepository,
				edoSettings);

			UseSigns(Signs(hasSuccessfulWithdrawal: true));
		}

		[Fact]
		public async Task CancelReceiptTask_DoesNotDeleteAggregates()
		{
			var task = new ReceiptEdoTask { Id = _taskId, FormalEdoRequest = Request(ReasonForLeaving.ForOwnNeeds) };
			AddItem(task);

			await CancelAsync(task);

			await AssertAggregatesNotDeletedAsync();
			Assert.Equal(EdoTaskStatus.Cancelled, task.Status);
			Assert.Equal(
				$"Агрегаты задачи {_taskId} сохранены при отмене: документ задачи - не УПД клиенту (чек, тендер или счёт)",
				Assert.Single(GetLogMessages()));
			_trueMarkCodeService.DidNotReceiveWithAnyArgs().GetAggregateCodesContaining(default, default);
			await _trueMarkCodeService.Received(1).RejectTaskProductCodesAsync(_uow, task, Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task CancelReceiptTask_SolvesActiveProblems()
		{
			var activeProblem = new ExceptionEdoTaskProblem
			{
				SourceName = nameof(EdoCodePoolMissingCodeException),
				State = TaskProblemState.Active
			};
			var solvedProblem = new ExceptionEdoTaskProblem
			{
				SourceName = "AlreadySolved",
				State = TaskProblemState.Solved
			};
			var task = new ReceiptEdoTask
			{
				Id = _taskId,
				FormalEdoRequest = Request(ReasonForLeaving.ForOwnNeeds),
				Problems = new ObservableList<EdoTaskProblem> { activeProblem, solvedProblem }
			};
			AddItem(task);

			await CancelAsync(task);

			Assert.Equal(TaskProblemState.Solved, activeProblem.State);
			Assert.Equal(TaskProblemState.Solved, solvedProblem.State);
			await _uow.Received(1).SaveAsync(activeProblem, cancellationToken: Arg.Any<CancellationToken>());
			await _uow.DidNotReceive().SaveAsync(solvedProblem, cancellationToken: Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task CancelTenderTask_DoesNotDeleteAggregates()
		{
			var task = new TenderEdoTask { Id = _taskId, FormalEdoRequest = Request(ReasonForLeaving.Tender) };
			AddItem(task);

			await CancelAsync(task);

			await AssertAggregatesNotDeletedAsync();
		}

		[Fact]
		public async Task CancelBillTask_DoesNotDeleteAggregates()
		{
			var task = DocumentTask(documentType: EdoDocumentType.Bill);
			UseCurrentUpd(task, Group());

			await CancelAsync(task);

			await AssertAggregatesNotDeletedAsync();
		}

		[Fact]
		public async Task CancelResaleUpdTask_DoesNotDeleteAggregates()
		{
			var task = DocumentTask(ReasonForLeaving.Resale);
			UseCurrentUpd(task, Group());

			await CancelAsync(task);

			await AssertAggregatesNotDeletedAsync();
		}

		[Fact]
		public async Task R3_1_CancelTaskWithoutCodesInDocument_DoesNotDeleteAggregates()
		{
			var task = DocumentTask();
			AddItem(task);

			await CancelAsync(task);

			await AssertAggregatesNotDeletedAsync();
		}

		[Fact]
		public async Task CancelOwnNeedsUpdTaskWithoutSigns_DoesNotDeleteAggregates()
		{
			UseSigns(Signs());
			var task = DocumentTask();
			UseCurrentUpd(task, Group());

			await CancelAsync(task);

			await AssertAggregatesNotDeletedAsync();
			Assert.Equal(EdoTaskStatus.Cancelled, task.Status);
		}

		public static TheoryData<string, OrderTaskCancellationSignsNode, bool, string> TrueMarkPassageCases =>
			new TheoryData<string, OrderTaskCancellationSignsNode, bool, string>
			{
				{
					"Документооборот без статуса после начала хранения",
					Signs(docflows: Docflow(_afterStorageStart)),
					false,
					"признаков прохождения через ЧЗ нет"
				},
				{
					"Документооборотов нет",
					Signs(),
					false,
					"признаков прохождения через ЧЗ нет"
				},
				{
					"Вывод из оборота",
					Signs(hasSuccessfulWithdrawal: true, docflows: Docflow(_afterStorageStart)),
					true,
					"есть успешный вывод из оборота по задаче"
				},
				{
					"Вывод из оборота и не принят ЧЗ",
					Signs(hasSuccessfulWithdrawal: true, docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)),
					true,
					"есть успешный вывод из оборота по задаче"
				},
				{
					"Принят ЧЗ",
					Signs(docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Accepted)),
					true,
					"положительный статус прослеживаемости ЧЗ"
				},
				{
					"Аннулирование принято ЧЗ",
					Signs(docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.CancellationAccepted)),
					true,
					"положительный статус прослеживаемости ЧЗ"
				},
				{
					"Аннулирование не принято ЧЗ",
					Signs(docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.CancellationRejected)),
					true,
					"положительный статус прослеживаемости ЧЗ"
				},
				{
					"Один документооборот не принят ЧЗ, другой принят",
					Signs(docflows: new[]
					{
						Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected),
						Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Accepted)
					}),
					true,
					"положительный статус прослеживаемости ЧЗ"
				},
				{
					"Не принят ЧЗ",
					Signs(docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)),
					false,
					"статус прослеживаемости «Не принято ЧЗ»"
				},
				{
					"Не принят ЧЗ, но подписан клиентом",
					Signs(hasAcceptedDocument: true, docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)),
					false,
					"статус прослеживаемости «Не принято ЧЗ»"
				},
				{
					"Один документооборот не принят ЧЗ, другой без статуса до начала хранения",
					Signs(docflows: new[]
					{
						Docflow(_beforeStorageStart),
						Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)
					}),
					false,
					"статус прослеживаемости «Не принято ЧЗ»"
				},
				{
					"Подписан клиентом, статуса нет",
					Signs(hasAcceptedDocument: true, docflows: Docflow(_afterStorageStart)),
					true,
					"документ подписан клиентом"
				},
				{
					"Документооборот без статуса до начала хранения",
					Signs(docflows: Docflow(_beforeStorageStart)),
					true,
					"документооборот создан до начала хранения статуса прослеживаемости ЧЗ, статуса нет"
				},
				{
					"Документообороты без статуса до и после начала хранения",
					Signs(docflows: new[] { Docflow(_afterStorageStart), Docflow(_beforeStorageStart) }),
					true,
					"документооборот создан до начала хранения статуса прослеживаемости ЧЗ, статуса нет"
				},
				{
					"Документооборот без статуса в момент начала хранения",
					Signs(docflows: Docflow(_storageStartDate)),
					false,
					"признаков прохождения через ЧЗ нет"
				}
			};

		[Theory]
		[MemberData(nameof(TrueMarkPassageCases))]
		public async Task CancelOwnNeedsUpdTask_AggregatesDeletedOnlyIfCodesPassedThroughTrueMark(
			string caseName,
			OrderTaskCancellationSignsNode signs,
			bool isDeleted,
			string reason)
		{
			UseSigns(signs);
			var task = DocumentTask();
			UseCurrentUpd(task, Group());

			await CancelAsync(task);

			var deleteCallsCount = _trueMarkCodeService.ReceivedCalls()
				.Count(x => x.GetMethodInfo().Name == nameof(ITrueMarkCodeHierarchyService.DeleteDocumentAggregateCodesAsync));
			Assert.True(deleteCallsCount == (isDeleted ? 1 : 0), caseName);
			Assert.Equal(
				isDeleted
					? $"Агрегаты документа задачи {_taskId} удаляются при отмене, коды прошли через ЧЗ: {reason}"
					: $"Агрегаты задачи {_taskId} сохранены при отмене: {reason}",
				Assert.Single(GetLogMessages()));
		}

		[Fact]
		public async Task CancelOwnNeedsUpdTaskWithSign_DeletesAggregatesOfCurrentUpd()
		{
			var task = DocumentTask();
			var group = Group();
			var bottle = Bottle();
			UseCurrentUpd(task, group, bottle);
			UseOldUpd(task, Group(), Bottle());

			await CancelAsync(task);

			await AssertAggregatesDeletedAsync(new[] { group }, new[] { bottle });
			AssertCodesRejectedAfterAggregatesDeleted(task);
		}

		[Fact]
		public async Task CancelOwnNeedsUpdTaskWithSignWithoutCurrentUpd_DeletesAggregatesOfOldUpd()
		{
			var task = DocumentTask();
			var group = Group();
			var bottle = Bottle();
			UseOldUpd(task, group, bottle);

			await CancelAsync(task);

			await AssertAggregatesDeletedAsync(new[] { group }, new[] { bottle });
		}

		[Fact]
		public async Task AcceptOrderTaskCancellation_OwnNeedsUpdTaskWithSign_DeletesAggregates()
		{
			var task = DocumentTask();
			task.Status = EdoTaskStatus.InCancellation;
			var group = Group();
			UseCurrentUpd(task, group);
			var orderDocument = new OrderEdoDocument { Id = _orderDocumentId, DocumentTaskId = _taskId };
			_uow.Session.GetAsync<OrderEdoDocument>(_orderDocumentId, Arg.Any<CancellationToken>()).Returns(orderDocument);
			_uow.Session.GetAsync<OrderEdoTask>(_taskId, Arg.Any<CancellationToken>()).Returns(task);

			await _service.AcceptOrderTaskCancellation(_orderDocumentId, CancellationToken.None);

			await AssertAggregatesDeletedAsync(new[] { group }, Array.Empty<TrueMarkIdentificationCode>());
			AssertCodesRejectedAfterAggregatesDeleted(task);
			Assert.Equal(EdoTaskStatus.Cancelled, task.Status);
		}

		[Fact]
		public async Task AcceptOrderTaskCancellation_ResaleUpdTask_DoesNotDeleteAggregates()
		{
			var task = DocumentTask(ReasonForLeaving.Resale);
			task.Status = EdoTaskStatus.InCancellation;
			UseCurrentUpd(task, Group());
			var orderDocument = new OrderEdoDocument { Id = _orderDocumentId, DocumentTaskId = _taskId };
			_uow.Session.GetAsync<OrderEdoDocument>(_orderDocumentId, Arg.Any<CancellationToken>()).Returns(orderDocument);
			_uow.Session.GetAsync<OrderEdoTask>(_taskId, Arg.Any<CancellationToken>()).Returns(task);

			await _service.AcceptOrderTaskCancellation(_orderDocumentId, CancellationToken.None);

			await AssertAggregatesNotDeletedAsync();
		}

		[Theory]
		[InlineData(null, EdoTaskStatus.Cancelled)]
		[InlineData(EdoDocumentStatus.InProgress, EdoTaskStatus.InCancellation)]
		public async Task CancellationRequest_UnlinksSourceCodesFromAggregates(EdoDocumentStatus? documentStatus, EdoTaskStatus expectedStatus)
		{
			var task = DocumentTask(ReasonForLeaving.Resale);
			AddItem(task);
			UseTask(task, documentStatus.HasValue ? new OrderEdoDocument { Status = documentStatus.Value } : null);

			await ConsumeCancellationRequestAsync(task);

			await _trueMarkCodeService.Received(1).UnlinkAggregateCodesAsync(
				_uow,
				_taskId,
				Arg.Is<IEnumerable<TrueMarkIdentificationCode>>(x => x.SequenceEqual(task.Items.Select(i => i.ProductCode.SourceCode))),
				Arg.Any<CancellationToken>());
			await AssertAggregatesNotDeletedAsync();
			Assert.Equal(expectedStatus, task.Status);
		}

		[Fact]
		public async Task CancellationRequest_OwnNeedsUpdTaskWithSign_DeletesAggregatesBeforeUnlink()
		{
			var task = DocumentTask();
			UseCurrentUpd(task, Group());
			UseTask(task, null);

			await ConsumeCancellationRequestAsync(task);

			Received.InOrder(() =>
			{
				_trueMarkCodeService.DeleteDocumentAggregateCodesAsync(
					_uow,
					_taskId,
					Arg.Any<IEnumerable<TrueMarkGroupCode>>(),
					Arg.Any<IEnumerable<TrueMarkIdentificationCode>>(),
					Arg.Any<CancellationToken>());
				_trueMarkCodeService.UnlinkAggregateCodesAsync(
					_uow,
					_taskId,
					Arg.Any<IEnumerable<TrueMarkIdentificationCode>>(),
					Arg.Any<CancellationToken>());
			});
		}

		[Fact]
		public async Task CancelTaskDirectly_KeepsLinksWithAggregates()
		{
			var task = DocumentTask(ReasonForLeaving.Resale);
			AddItem(task);

			await CancelAsync(task);

			Assert.Equal(EdoTaskStatus.Cancelled, task.Status);
			await _trueMarkCodeService.DidNotReceiveWithAnyArgs().UnlinkAggregateCodesAsync(default, default, default, default);
		}

		private async Task CancelAsync(EdoTask task)
		{
			UseTask(task, null);

			await _service.CancelTask(task.Id, "Тест", needPublish: false, CancellationToken.None);
		}

		private async Task ConsumeCancellationRequestAsync(EdoTask task)
		{
			var context = Substitute.For<ConsumeContext<RequestTaskCancellationEvent>>();
			context.Message.Returns(new RequestTaskCancellationEvent { TaskId = task.Id, Reason = "Тест" });

			await new EdoCancellationConsumer(Substitute.For<ILogger<EdoCancellationConsumer>>(), _service).Consume(context);
		}

		private void UseTask(EdoTask task, OrderEdoDocument document)
		{
			_uow.Session.GetAsync<EdoTask>(task.Id, Arg.Any<CancellationToken>()).Returns(task);
			_uow.Session.QueryOver<OrderEdoDocument>()
				.Where(Arg.Any<Expression<Func<OrderEdoDocument, bool>>>())
				.SingleOrDefaultAsync(Arg.Any<CancellationToken>())
				.Returns(document);
		}

		private IReadOnlyList<string> GetLogMessages() =>
			_logger.ReceivedCalls()
				.Where(x => x.GetMethodInfo().Name == nameof(ILogger.Log))
				.Select(x => x.GetArguments()[2].ToString())
				.ToList();

		private async Task AssertAggregatesNotDeletedAsync()
		{
			await _trueMarkCodeService.DidNotReceiveWithAnyArgs()
				.DeleteDocumentAggregateCodesAsync(default, default, default, default, default);
		}

		private async Task AssertAggregatesDeletedAsync(
			IEnumerable<TrueMarkGroupCode> groupCodes,
			IEnumerable<TrueMarkIdentificationCode> individualCodes)
		{
			await _trueMarkCodeService.Received(1).DeleteDocumentAggregateCodesAsync(
				_uow,
				_taskId,
				Arg.Is<IEnumerable<TrueMarkGroupCode>>(x => x.SequenceEqual(groupCodes)),
				Arg.Is<IEnumerable<TrueMarkIdentificationCode>>(x => x.SequenceEqual(individualCodes)),
				Arg.Any<CancellationToken>());
		}

		private void AssertCodesRejectedAfterAggregatesDeleted(OrderEdoTask task)
		{
			Received.InOrder(() =>
			{
				_trueMarkCodeService.DeleteDocumentAggregateCodesAsync(
					_uow,
					_taskId,
					Arg.Any<IEnumerable<TrueMarkGroupCode>>(),
					Arg.Any<IEnumerable<TrueMarkIdentificationCode>>(),
					Arg.Any<CancellationToken>());
				_trueMarkCodeService.RejectTaskProductCodesAsync(_uow, task, Arg.Any<CancellationToken>());
			});
		}

		private void UseSigns(OrderTaskCancellationSignsNode signs)
		{
			_edoRepository.GetOrderTaskCancellationSignsAsync(_uow, _taskId, _orderId, Arg.Any<CancellationToken>())
				.Returns(signs);
		}

		private static OrderTaskCancellationSignsNode Signs(
			bool hasSuccessfulWithdrawal = false,
			bool hasAcceptedDocument = false,
			params DocflowSignNode[] docflows) =>
			new OrderTaskCancellationSignsNode
			{
				HasSuccessfulWithdrawal = hasSuccessfulWithdrawal,
				HasAcceptedDocument = hasAcceptedDocument,
				Docflows = docflows
			};

		private static DocflowSignNode Docflow(DateTime creationTime, TrueMarkTraceabilityStatus? traceabilityStatus = null) =>
			new DocflowSignNode
			{
				CreationTime = creationTime,
				TrueMarkTraceabilityStatus = traceabilityStatus
			};

		private static PrimaryEdoRequest Request(ReasonForLeaving reasonForLeaving) =>
			new PrimaryEdoRequest
			{
				Order = new OrderWithClient(new CounterpartyEntity { ReasonForLeaving = reasonForLeaving }) { Id = _orderId }
			};

		private static DocumentEdoTask DocumentTask(
			ReasonForLeaving reasonForLeaving = ReasonForLeaving.ForOwnNeeds,
			EdoDocumentType documentType = EdoDocumentType.UPD) =>
			new DocumentEdoTask
			{
				Id = _taskId,
				Status = EdoTaskStatus.InProgress,
				DocumentType = documentType,
				FormalEdoRequest = Request(reasonForLeaving)
			};

		private static void AddItem(OrderEdoTask task)
		{
			task.Items.Add(new EdoTaskItem
			{
				CustomerEdoTask = task,
				ProductCode = new AutoTrueMarkProductCode
				{
					SourceCode = Bottle(),
					ResultCode = Bottle(),
					SourceCodeStatus = SourceProductCodeStatus.Accepted
				}
			});
		}

		private static void UseCurrentUpd(
			DocumentEdoTask task,
			TrueMarkGroupCode groupCode,
			TrueMarkIdentificationCode individualCode = null)
		{
			var position = new UpdInventPosition();
			position.Codes.Add(new UpdProductCode { GroupCode = groupCode });

			if(individualCode != null)
			{
				position.Codes.Add(new UpdProductCode { IndividualCode = individualCode });
			}

			task.Upd = new EdoUpdDocument();
			task.Upd.InventPositions.Add(position);
		}

		private static void UseOldUpd(
			DocumentEdoTask task,
			TrueMarkGroupCode groupCode,
			TrueMarkIdentificationCode individualCode)
		{
			var position = new EdoUpdInventPosition();
			position.Codes.Add(new EdoUpdInventPositionCode { GroupCode = groupCode });
			position.Codes.Add(new EdoUpdInventPositionCode { IndividualCode = individualCode });
			task.UpdInventPositions.Add(position);
		}

		private static int _nextId = 1;

		private class OrderWithClient : OrderEntity
		{
			public OrderWithClient(CounterpartyEntity client)
			{
				Client = client;
			}
		}

		private static TrueMarkGroupCode Group() =>
			new TrueMarkGroupCode { Id = _nextId++, GTIN = "group-gtin", SerialNumber = $"group-{_nextId}" };

		private static TrueMarkIdentificationCode Bottle() =>
			new TrueMarkIdentificationCode { Id = _nextId++, Gtin = "bottle-gtin", SerialNumber = $"bottle-{_nextId}" };
	}
}
