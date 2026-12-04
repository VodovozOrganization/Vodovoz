using TrueMark.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Core.Infrastructure;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.TrueMark;
using Edo.Admin;
using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problem.Routine.Services.NewEdoTasksResend;
using Edo.Problems;
using Edo.Problems.Custom;
using Edo.Problems.Exception;
using Edo.Transport;
using EdoService.Library.Factories;
using MassTransit;
using Microsoft.Extensions.Logging;
using NHibernate;
using NSubstitute;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using QS.Project.Domain;
using QS.Services;
using Taxcom.Docflow.Utility;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Controllers;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Domain.Orders;
using Vodovoz.Services;
using VodovozBusiness.Errors.Edo;
using VodovozBusiness.Services.Edo;
using Xunit;
using IOrderRepository = Vodovoz.EntityRepositories.Orders.IOrderRepository;
using IOrganizationRepository = Vodovoz.Core.Data.Repositories.IOrganizationRepository;

namespace EdoServices.Tests
{
	public class EdoServiceTests
	{
		private readonly ILogger<EdoService.Library.EdoService> _edoServiceLogger;
		private readonly IEmployeeService _employeeService;
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly IUnitOfWork _uow;
		private readonly IOrderRepository _orderRepository;
		private readonly IEdoRepository _edoRepository;
		private readonly IOrganizationRepository _organizationRepository;
		private readonly IGenericRepository<FormalEdoRequest> _edoRequestRepository;
		private readonly IGenericRepository<OrderEdoTask> _edoTaskRepository;
		private readonly IEdoRequestCreatedEventPublisher _edoRequestCreatedEventPublisher;
		private readonly IOrderEdoTaskCreatedEventPublisher _orderEdoTaskCreatedEventPublisher;
		private readonly ICounterpartyEdoAccountEntityController _counterpartyEdoAccountEntityController;
		private readonly IBus _bus;
		private readonly TransactionalOutbox.MassTransit.IUnitOfWorkOutbox<IBus> _outbox;
		private readonly EdoCancellationService _edoCancellationService;
		private readonly IEdoCancellationValidator _edoCancellationValidator;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly IUserService _userService;
		private readonly ITaxcomApiFactory _taxcomApiFactory;
		private readonly IEnumerable<IInformalEdoRequestFactory> _requestFactories;
		private readonly IManualEdoRequestFactory _manualEdoRequestFactory;
		private readonly EdoService.Library.EdoService _edoService;
		private readonly EdoProblemRegistrar _problemRegistrar;
		private readonly EdoTaskCustomSourcesPersister _customSourcesPersister;
		private readonly EdoTaskExceptionSourcesPersister _exceptionSourcesPersister;

		public EdoServiceTests()
		{
			_edoServiceLogger = Substitute.For<ILogger<EdoService.Library.EdoService>>();

			_employeeService = Substitute.For<IEmployeeService>();

			_uowFactory = Substitute.For<IUnitOfWorkFactory>();
			_uow = Substitute.For<IUnitOfWork>();
			_orderRepository = Substitute.For<IOrderRepository>();
			_edoRepository = Substitute.For<IEdoRepository>();
			_organizationRepository = Substitute.For<IOrganizationRepository>();

			_edoRequestRepository = Substitute.For<IGenericRepository<FormalEdoRequest>>();
			_edoTaskRepository = Substitute.For<IGenericRepository<OrderEdoTask>>();

			_edoRequestCreatedEventPublisher = Substitute.For<IEdoRequestCreatedEventPublisher>();
			_bus = Substitute.For<IBus>();
			_outbox = Substitute.For<TransactionalOutbox.MassTransit.IUnitOfWorkOutbox<IBus>>();
			_outbox.GetPublishEndpoint(Arg.Any<IUnitOfWork>()).Returns(_bus);
			_orderEdoTaskCreatedEventPublisher = new OrderEdoTaskCreatedEventPublisher(
				Substitute.For<ILogger<OrderEdoTaskCreatedEventPublisher>>(),
				_outbox);
			_requestFactories = Enumerable.Empty<IInformalEdoRequestFactory>();
			_manualEdoRequestFactory = Substitute.For<IManualEdoRequestFactory>();

			_customSourcesPersister = Substitute.For<EdoTaskCustomSourcesPersister>(
				_uowFactory,
				Enumerable.Empty<EdoTaskProblemCustomSource>()
			);

			_exceptionSourcesPersister = Substitute.For<EdoTaskExceptionSourcesPersister>(
				_uowFactory,
				Enumerable.Empty<EdoTaskProblemExceptionSource>()
			);

			_problemRegistrar = Substitute.For<EdoProblemRegistrar>(
				_uow,
				_uowFactory,
				_customSourcesPersister,
				_exceptionSourcesPersister,
				Substitute.For<Notifications.Infrastructure.INotificationPublisher<EdoNotifications.Contracts.EdoNotificationMessage>>()
			);

			_edoCancellationValidator = Substitute.For<IEdoCancellationValidator>();
			_publishEndpoint = Substitute.For<IPublishEndpoint>();
			var cancellationOutbox = Substitute.For<TransactionalOutbox.MassTransit.IUnitOfWorkOutbox<IBus>>();
			cancellationOutbox.GetPublishEndpoint(Arg.Any<IUnitOfWork>()).Returns(_publishEndpoint);
			_edoCancellationService = new EdoCancellationService(
				Substitute.For<ILogger<EdoCancellationService>>(),
				_uow,
				_edoCancellationValidator,
				_problemRegistrar,
				Substitute.For<ITrueMarkCodeHierarchyService>(),
				cancellationOutbox,
				_edoRepository,
				new Edo.Admin.Aggregation.TrueMarkPassageCheckService(Substitute.For<Vodovoz.Settings.Edo.IEdoSettings>())
				);
			_userService = Substitute.For<IUserService>();

			_taxcomApiFactory = Substitute.For<ITaxcomApiFactory>();

			_counterpartyEdoAccountEntityController = Substitute.For<ICounterpartyEdoAccountEntityController>();

			_edoService = new EdoService.Library.EdoService(
				_edoServiceLogger,
				_uowFactory,
				_orderRepository,
				_organizationRepository,
				_edoRepository,
				_userService,
				_employeeService,
				_edoCancellationService,
				_taxcomApiFactory,
				_edoRequestRepository,
				_edoTaskRepository,
				_counterpartyEdoAccountEntityController,
				_edoRequestCreatedEventPublisher,
				_orderEdoTaskCreatedEventPublisher,
				_requestFactories,
				_manualEdoRequestFactory,
				_outbox
			);
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenTaskNotFound_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			_uowFactory.CreateWithoutRoot(Arg.Any<string>())
				.ReturnsForAnyArgs(x => {
					var uow = Substitute.For<IUnitOfWork>();
					uow.Session.Get<ReceiptEdoTask>(taskId).Returns((ReceiptEdoTask)null);
					return uow;
				});

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e.Code == EdoErrors.HasProblem.Code);
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenOrderNotFound_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = null
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e.Code == EdoErrors.HasProblem.Code);
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenTaskIsCompleted_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.Completed,
				ReceiptStatus = EdoReceiptStatus.New,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e == EdoErrors.CreateCannotResendCompletedTask(taskId));
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenReceiptIsCompleted_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.Completed,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e == EdoErrors.CreateCannotResendCompletedReceipt(taskId));
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenReceiptIsSavedToPool_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.SavedToPool,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e == EdoErrors.CreateCannotResendReceiptFromSavedToPool(taskId));
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenFiscalDocumentHasCompletedStage_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.New,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				},
				FiscalDocuments = new ObservableList<EdoFiscalDocument>
				{
					new() {
						Stage = FiscalDocumentStage.Completed,
						Status = FiscalDocumentStatus.None,
						FiscalNumber = null
					}
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.NotEmpty(result.Errors);
			Assert.Contains(result.Errors, e => e == EdoErrors.CreateCannotResendCompletedReceipt(taskId));
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenFiscalDocumentHasFiscalNumber_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.New,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				},
				FiscalDocuments = new ObservableList<EdoFiscalDocument>
				{
					new() {
						Stage = FiscalDocumentStage.Preparing,
						Status = FiscalDocumentStatus.None,
						FiscalNumber = "1234567890"
					}
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e == EdoErrors.CreateCannotResendCompletedReceipt(taskId));
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenFiscalDocumentIsPrinted_ReturnsFailure()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.New,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				},
				FiscalDocuments = new ObservableList<EdoFiscalDocument>
				{
					new() {
						Stage = FiscalDocumentStage.Preparing,
						Status = FiscalDocumentStatus.Printed,
						FiscalNumber = null
					}
				}
			};

			SetupUowFactoryForReceiptEdoTask(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, e => e == EdoErrors.CreateCannotResendCompletedReceipt(taskId));
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenValid_ResendsSuccessfully()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var productCode = new CarLoadDocumentItemTrueMarkProductCode
			{
				Id = 1,
				SourceCode = new TrueMarkIdentificationCode { Id = 1 }
			};
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.New,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				},
				Items = new ObservableList<EdoTaskItem>
				{
					new() {
						ProductCode = productCode,
						CustomerEdoTask = null
					}
				},
				FiscalDocuments = new ObservableList<EdoFiscalDocument>()
			};

			SetupUowFactoryForReceiptEdoTaskWithRequest(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsSuccess);
			Assert.Equal(EdoReceiptStatus.New, receiptTask.ReceiptStatus);
		}

		[Fact]
		public async Task ResendReceiptDocument_WhenValidWithFiscalDocuments_ResendsSuccessfully()
		{
			// Arrange
			var taskId = 123;
			var order = new OrderEntity { Id = 1 };
			var productCode = new CarLoadDocumentItemTrueMarkProductCode
			{
				Id = 1,
				SourceCode = new TrueMarkIdentificationCode { Id = 1 }
			};
			var receiptTask = new ReceiptEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.New,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				},
				Items = new ObservableList<EdoTaskItem>
				{
					new() {
						ProductCode = productCode,
						CustomerEdoTask = null
					}
				},
				FiscalDocuments = new ObservableList<EdoFiscalDocument>
				{
					new() {
						Stage = FiscalDocumentStage.Preparing,
						Status = FiscalDocumentStatus.Queued,
						FiscalNumber = null
					}
				}
			};

			SetupUowFactoryForReceiptEdoTaskWithRequest(receiptTask);

			// Act
			var result = await _edoService.ResendReceiptDocument(taskId);

			// Assert
			Assert.True(result.IsSuccess);
			Assert.Equal(EdoReceiptStatus.New, receiptTask.ReceiptStatus);
		}

		[Fact]
		public void CanResend_WhenStatusIsCancelled_ReturnsTrue()
		{
			// Act
			var result = _edoService.CanResendEdoDocument(EdoDocumentStatus.Cancelled);

			// Assert
			Assert.True(result);
		}

		[Fact]
		public void CanResend_WhenStatusIsError_ReturnsTrue()
		{
			// Act
			var result = _edoService.CanResendEdoDocument(EdoDocumentStatus.Error);

			// Assert
			Assert.True(result);
		}

		[Fact]
		public void CanResend_WhenStatusIsNull_ReturnsFalse()
		{
			// Act
			var result = _edoService.CanResendEdoDocument(null);

			// Assert
			Assert.False(result);
		}

		[Fact]
		public void CanResend_WhenStatusIsNotResendable_ReturnsFalse()
		{
			// Act
			var result = _edoService.CanResendEdoDocument(EdoDocumentStatus.InProgress);

			// Assert
			Assert.False(result);
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenPoolRequestAlreadyExists_ReturnsFailure()
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			var withdrawalTask = new WithdrawalEdoTask { Id = 321 };
			var withdrawalRequest = new WithdrawalEdoRequest
			{
				BaseDocumentEdoTask = edoTask,
				Task = withdrawalTask
			};
			var withdrawalDocument = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask
			};
			var poolRequest = new ManualEdoRequest
			{
				Order = order,
				Task = null
			};

			SetupUowFactoryForDocumentEdoTask(
				edoTask,
				withdrawalRequests: new[] { withdrawalRequest },
				trueMarkDocuments: new[] { withdrawalDocument });
			_edoRepository.GetOrderEdoDocumentByTaskId(Arg.Any<IUnitOfWork>(), taskId)
				.Returns(new OrderEdoDocument { DocumentTaskId = taskId, Status = EdoDocumentStatus.Warning });
			_edoRequestRepository.GetCount(
				Arg.Any<IUnitOfWork>(),
				Arg.Any<Expression<Func<FormalEdoRequest, bool>>>())
				.Returns(callInfo =>
				{
					var predicate = callInfo.Arg<Expression<Func<FormalEdoRequest, bool>>>().Compile();
					return predicate(poolRequest) ? 1 : 0;
				});

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, error => error.Code == "DocumentHasOtherRequests");
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenWithdrawalRequestDoesNotExist_ReturnsFailure()
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			var orderDocument = new OrderEdoDocument
			{
				DocumentTaskId = taskId,
				Status = EdoDocumentStatus.Warning
			};
			var uow = Substitute.For<IUnitOfWork>();
			var transactionOpened = false;
			uow.When(x => x.OpenTransaction()).Do(_ => transactionOpened = true);
			uow.Session.Get<OrderEdoTask>(taskId, LockMode.Upgrade).Returns(_ =>
			{
				Assert.True(transactionOpened);
				return edoTask;
			});
			uow.Session.Get<DocumentEdoTask>(taskId).Returns(edoTask);
			uow.GetAll<EdoResendAfterTrueMarkCancellationRequest>()
				.Returns(Array.Empty<EdoResendAfterTrueMarkCancellationRequest>().AsQueryable());
			_edoRepository.GetWithdrawalTaskIdsForBaseTask(uow, taskId)
				.Returns(Array.Empty<int>());
			_edoRepository.GetSuccessfulWithdrawalDocumentsForTask(uow, taskId, Arg.Any<int>())
				.Returns(Array.Empty<TrueMarkDocument>());
			_uowFactory.CreateWithoutRoot(Arg.Any<string>()).ReturnsForAnyArgs(uow);
			_edoRepository.GetOrderEdoDocumentByTaskId(uow, taskId).Returns(orderDocument);

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, error => error == EdoErrors.SuccessfulWithdrawalForResendNotFound);
			uow.DidNotReceive().Save(Arg.Any<EdoResendAfterTrueMarkCancellationRequest>());
			uow.DidNotReceive().Commit();
			_publishEndpoint.DidNotReceiveWithAnyArgs().Publish(default(RequestDocflowCancellationEvent), default);
			_edoRequestCreatedEventPublisher.DidNotReceiveWithAnyArgs().Publish(default, default, default);
		}

		[Theory]
		[InlineData(EdoDocumentStatus.Warning)]
		[InlineData(EdoDocumentStatus.CompletedWithDivergences)]
		public void ResendWithOriginalCodes_WhenWithdrawalDocumentExists_CreatesCancellationRequestWithoutPublishingResend(
			EdoDocumentStatus status)
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var sourceCode = new TrueMarkIdentificationCode { RawCode = "test-code" };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			edoTask.Items.Add(new EdoTaskItem
			{
				CustomerEdoTask = edoTask,
				ProductCode = new AutoTrueMarkProductCode { SourceCode = sourceCode }
			});
			var withdrawalTask = new WithdrawalEdoTask { Id = 321 };
			var withdrawalRequest = new WithdrawalEdoRequest
			{
				BaseDocumentEdoTask = edoTask,
				Task = withdrawalTask
			};
			var withdrawalDocument = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask
			};
			var resendRequest = new ManualEdoRequest { Id = 456, Order = order };
			TrueMarkProductCode[] createdCodes = null;
			var orderDocument = new OrderEdoDocument
			{
				DocumentTaskId = taskId,
				Status = status
			};
			var uow = Substitute.For<IUnitOfWork>();
			var transactionOpened = false;
			uow.When(x => x.OpenTransaction()).Do(_ => transactionOpened = true);
			uow.Session.Get<OrderEdoTask>(taskId, LockMode.Upgrade).Returns(_ =>
			{
				Assert.True(transactionOpened);
				return edoTask;
			});
			uow.Session.Get<DocumentEdoTask>(taskId).Returns(edoTask);
			uow.Session.GetAsync<EdoTask>(taskId, Arg.Any<CancellationToken>()).Returns(edoTask);
			uow.Session.QueryOver<OrderEdoDocument>()
				.Where(Arg.Any<Expression<Func<OrderEdoDocument, bool>>>())
				.SingleOrDefaultAsync(Arg.Any<CancellationToken>())
				.Returns(orderDocument);
			uow.GetAll<EdoResendAfterTrueMarkCancellationRequest>()
				.Returns(Array.Empty<EdoResendAfterTrueMarkCancellationRequest>().AsQueryable());
			_edoRepository.GetWithdrawalTaskIdsForBaseTask(uow, taskId)
				.Returns(new[] { withdrawalRequest.Task.Id });
			_edoRepository.GetSuccessfulWithdrawalDocumentsForTask(uow, taskId, Arg.Any<int>())
				.Returns(new[] { withdrawalDocument });
			_uowFactory.CreateWithoutRoot(Arg.Any<string>()).ReturnsForAnyArgs(uow);
			_edoRepository.GetOrderEdoDocumentByTaskId(uow, taskId).Returns(orderDocument);
			_userService.GetCurrentUser().Returns(new UserBase { Name = "Тестовый пользователь" });
			_edoCancellationValidator.CanCancelEdoTask(edoTask).Returns(true);
			_manualEdoRequestFactory.Create(
				uow,
				order,
				Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(callInfo =>
				{
					createdCodes = callInfo.Arg<IEnumerable<TrueMarkProductCode>>().ToArray();
					return resendRequest;
				});

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsSuccess);
			var createdCode = Assert.IsType<AutoTrueMarkProductCode>(Assert.Single(createdCodes));
			Assert.Same(sourceCode, createdCode.SourceCode);
			Assert.Equal(SourceProductCodeStatus.New, createdCode.SourceCodeStatus);
			Assert.Equal(EdoTaskStatus.InCancellation, edoTask.Status);
			uow.Received().Save(resendRequest);
			uow.Received().Save(Arg.Is<EdoResendAfterTrueMarkCancellationRequest>(request =>
				request.Order == order
				&& request.OriginalEdoTask == edoTask
				&& request.ResendEdoRequest == resendRequest
				&& request.WithdrawalDocument == withdrawalDocument
				&& request.Status == EdoResendAfterTrueMarkCancellationStatus.WaitingForCancellation));
			uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
			uow.Received().Commit();
			_publishEndpoint.Received(1).Publish(
				Arg.Is<RequestDocflowCancellationEvent>(x =>
					x.TaskId == taskId
					&& x.Reason.Contains("Тестовый пользователь")),
				Arg.Any<CancellationToken>());
			_edoRequestCreatedEventPublisher.DidNotReceiveWithAnyArgs().Publish(default, default, default);
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenWithdrawalRequestExistsWithoutSuccessfulDocument_ReturnsFailure()
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			var withdrawalRequest = new WithdrawalEdoRequest
			{
				BaseDocumentEdoTask = edoTask,
				Task = new WithdrawalEdoTask { Id = 321 }
			};

			SetupUowFactoryForDocumentEdoTask(
				edoTask,
				withdrawalRequests: new[] { withdrawalRequest },
				trueMarkDocuments: Array.Empty<TrueMarkDocument>());
			_edoRepository.GetOrderEdoDocumentByTaskId(Arg.Any<IUnitOfWork>(), taskId)
				.Returns(new OrderEdoDocument { DocumentTaskId = taskId, Status = EdoDocumentStatus.Warning });

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, error => error == EdoErrors.SuccessfulWithdrawalForResendNotFound);
			_edoRequestCreatedEventPublisher.DidNotReceiveWithAnyArgs().Publish(default, default, default);
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenOneWaterAndOnePetFood_CreatesTwoCancellationRequestsAndSucceeds()
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			var withdrawalTask = new WithdrawalEdoTask { Id = 321 };
			var withdrawalRequest = new WithdrawalEdoRequest
			{
				BaseDocumentEdoTask = edoTask,
				Task = withdrawalTask
			};
			var waterDoc = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask,
				ProductGroup = TrueMarkProductGroup.water
			};
			var petFoodDoc = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask,
				ProductGroup = TrueMarkProductGroup.petfood
			};
			var resendRequest = new ManualEdoRequest { Id = 456, Order = order };

			var uow = Substitute.For<IUnitOfWork>();
			uow.GetAll<EdoResendAfterTrueMarkCancellationRequest>()
				.Returns(Array.Empty<EdoResendAfterTrueMarkCancellationRequest>().AsQueryable());
			_edoRepository.GetWithdrawalTaskIdsForBaseTask(uow, taskId)
				.Returns(new[] { withdrawalRequest.Task.Id });
			_edoRepository.GetSuccessfulWithdrawalDocumentsForTask(uow, taskId, Arg.Any<int>())
				.Returns(new[] { waterDoc, petFoodDoc });
			_uowFactory.CreateWithoutRoot(Arg.Any<string>()).ReturnsForAnyArgs(uow);
			_edoRepository.GetOrderEdoDocumentByTaskId(uow, taskId)
				.Returns(new OrderEdoDocument { DocumentTaskId = taskId, Status = EdoDocumentStatus.Warning });
			_manualEdoRequestFactory.Create(uow, order, Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(resendRequest);

			var savedCancellationRequests = new List<EdoResendAfterTrueMarkCancellationRequest>();
			uow.When(x => x.Save(Arg.Any<EdoResendAfterTrueMarkCancellationRequest>()))
				.Do(call => savedCancellationRequests.Add(call.Arg<EdoResendAfterTrueMarkCancellationRequest>()));

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsSuccess);
			Assert.Equal(2, savedCancellationRequests.Count);
			Assert.Contains(savedCancellationRequests, r => r.WithdrawalDocument == waterDoc);
			Assert.Contains(savedCancellationRequests, r => r.WithdrawalDocument == petFoodDoc);
			uow.Received(1).Commit();
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenTwoWaterDocuments_ReturnsMultipleSuccessfulWithdrawalsFoundFailure()
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			var withdrawalTask = new WithdrawalEdoTask { Id = 321 };
			var withdrawalRequest = new WithdrawalEdoRequest
			{
				BaseDocumentEdoTask = edoTask,
				Task = withdrawalTask
			};
			var waterDoc1 = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask,
				ProductGroup = TrueMarkProductGroup.water
			};
			var waterDoc2 = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask,
				ProductGroup = TrueMarkProductGroup.water
			};

			var uow = Substitute.For<IUnitOfWork>();
			uow.GetAll<EdoResendAfterTrueMarkCancellationRequest>()
				.Returns(Array.Empty<EdoResendAfterTrueMarkCancellationRequest>().AsQueryable());
			_edoRepository.GetWithdrawalTaskIdsForBaseTask(uow, taskId)
				.Returns(new[] { withdrawalRequest.Task.Id });
			_edoRepository.GetSuccessfulWithdrawalDocumentsForTask(uow, taskId, Arg.Any<int>())
				.Returns(new[] { waterDoc1, waterDoc2 });
			_uowFactory.CreateWithoutRoot(Arg.Any<string>()).ReturnsForAnyArgs(uow);
			_edoRepository.GetOrderEdoDocumentByTaskId(uow, taskId)
				.Returns(new OrderEdoDocument { DocumentTaskId = taskId, Status = EdoDocumentStatus.Warning });

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, error => error == EdoErrors.MultipleSuccessfulWithdrawalsForResendFound);
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenPartialFailure_RetriesOnlyFailedRequest()
		{
			var taskId = 123;
			var failedRequest = new EdoResendAfterTrueMarkCancellationRequest
			{
				Id = 1,
				OriginalEdoTask = new DocumentEdoTask { Id = taskId },
				Status = EdoResendAfterTrueMarkCancellationStatus.CancellationFailed,
				ErrorMessage = "Error"
			};
			var readyRequest = new EdoResendAfterTrueMarkCancellationRequest
			{
				Id = 2,
				OriginalEdoTask = new DocumentEdoTask { Id = taskId },
				Status = EdoResendAfterTrueMarkCancellationStatus.ReadyToResend
			};

			var uow = Substitute.For<IUnitOfWork>();
			uow.GetAll<EdoResendAfterTrueMarkCancellationRequest>()
				.Returns(new[] { failedRequest, readyRequest }.AsQueryable());
			_uowFactory.CreateWithoutRoot(Arg.Any<string>()).ReturnsForAnyArgs(uow);

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsSuccess);
			Assert.Equal(EdoResendAfterTrueMarkCancellationStatus.WaitingForCancellation, failedRequest.Status);
			Assert.Equal(EdoResendAfterTrueMarkCancellationStatus.ReadyToResend, readyRequest.Status);
			uow.Received(1).Save(failedRequest);
			uow.DidNotReceive().Save(readyRequest);
			uow.Received(1).Commit();
		}

		[Fact]
		public void ResendWithOriginalCodes_WhenDocflowHasActiveDiscrepancy_ReturnsFailure()
		{
			var taskId = 123;
			var order = new OrderEntity { Id = 1, OrderStatus = OrderStatus.NewOrder };
			var edoTask = CreateDocumentEdoTask(taskId, order);
			var withdrawalTask = new WithdrawalEdoTask { Id = 321 };
			var withdrawalRequest = new WithdrawalEdoRequest
			{
				BaseDocumentEdoTask = edoTask,
				Task = withdrawalTask
			};
			var withdrawalDocument = new TrueMarkDocument
			{
				Order = order,
				Guid = Guid.NewGuid(),
				IsSuccess = true,
				Type = TrueMarkDocument.TrueMarkDocumentType.Withdrawal,
				WithdrawalEdoTask = withdrawalTask
			};

			SetupUowFactoryForDocumentEdoTask(
				edoTask,
				withdrawalRequests: new[] { withdrawalRequest },
				trueMarkDocuments: new[] { withdrawalDocument });
			_edoRepository.GetOrderEdoDocumentByTaskId(Arg.Any<IUnitOfWork>(), taskId)
				.Returns(new OrderEdoDocument
				{
					DocumentTaskId = taskId,
					Status = EdoDocumentStatus.CompletedWithDivergences,
					DiscrepancyState = EdoDiscrepancyState.Active
				});

			var result = _edoService.ResendEdoDocumentWithOriginalCodes(taskId);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, error => error == EdoErrors.DocflowWithDiscrepancyCanResendOnlyInDiscrepancyDialog);
			_edoRequestCreatedEventPublisher.DidNotReceiveWithAnyArgs().Publish(default, default, default);
		}

		[Theory]
		[InlineData(EdoDocumentStatus.InProgress)]
		[InlineData(EdoDocumentStatus.Sent)]
		public void ResendEdoDocumentWithCancellation_WhenTaskIsCancelling_CreatesAndPublishesManualRequest(
			EdoDocumentStatus documentStatus)
		{
			var taskId = 123;
			var sourceCode = new TrueMarkIdentificationCode { RawCode = "test-code" };
			var resendRequest = new ManualEdoRequest { Id = 456 };
			var context = SetupResendWithCancellationContext(
				taskId,
				documentStatus,
				EdoTaskStatus.InCancellation);
			context.Task.Items.Add(new EdoTaskItem
			{
				CustomerEdoTask = context.Task,
				ProductCode = new AutoTrueMarkProductCode { SourceCode = sourceCode }
			});
			resendRequest.Order = context.Order;
			TrueMarkProductCode[] createdCodes = null;
			_manualEdoRequestFactory.Create(
				context.Uow,
				context.Order,
				Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(callInfo =>
				{
					createdCodes = callInfo.Arg<IEnumerable<TrueMarkProductCode>>().ToArray();
					return resendRequest;
				});

			var result = _edoService.ResendEdoDocumentWithCancellation(taskId);

			Assert.True(result.IsSuccess);
			var createdCode = Assert.IsType<AutoTrueMarkProductCode>(Assert.Single(createdCodes));
			Assert.Same(sourceCode, createdCode.SourceCode);
			Assert.Equal(SourceProductCodeStatus.New, createdCode.SourceCodeStatus);
			context.Uow.Received().Save(resendRequest);
			_edoRequestCreatedEventPublisher.Received(1).Publish(
				context.Uow,
				resendRequest.Id,
				"Ручная переотправка документов ЭДО");
		}

		[Theory]
		[InlineData(EdoDocumentStatus.WaitingForCancellation)]
		[InlineData(EdoDocumentStatus.Succeed)]
		[InlineData(EdoDocumentStatus.Warning)]
		[InlineData(EdoDocumentStatus.CompletedWithDivergences)]
		[InlineData(EdoDocumentStatus.NotAccepted)]
		[InlineData(EdoDocumentStatus.Cancelled)]
		[InlineData(EdoDocumentStatus.Error)]
		[InlineData(EdoDocumentStatus.NotStarted)]
		[InlineData(EdoDocumentStatus.Unknown)]
		public void ResendEdoDocumentWithCancellation_WhenStatusIsNotAllowed_ReturnsFailure(
			EdoDocumentStatus documentStatus)
		{
			var taskId = 123;
			SetupResendWithCancellationContext(
				taskId,
				documentStatus,
				EdoTaskStatus.InCancellation);

			var result = _edoService.ResendEdoDocumentWithCancellation(taskId);

			Assert.True(result.IsFailure);
			_manualEdoRequestFactory.DidNotReceiveWithAnyArgs().Create(default, default, default);
		}

		[Theory]
		[InlineData(EdoDocumentStatus.InProgress)]
		[InlineData(EdoDocumentStatus.Sent)]
		public void ResendEdoDocumentWithCancellation_WhenActiveTaskIsNotCancelling_RequestsCancellation(
			EdoDocumentStatus documentStatus)
		{
			var taskId = 123;
			var context = SetupResendWithCancellationContext(taskId, documentStatus);
			context.Uow.Session.GetAsync<EdoTask>(taskId, Arg.Any<CancellationToken>())
				.Returns(context.Task);

			var result = _edoService.ResendEdoDocumentWithCancellation(taskId);

			Assert.True(result.IsFailure);
			_edoCancellationValidator.Received(1).CanCancelEdoTask(context.Task);
			_manualEdoRequestFactory.DidNotReceiveWithAnyArgs().Create(default, default, default);
		}

		[Theory]
		[InlineData(EdoDocumentStatus.InProgress)]
		[InlineData(EdoDocumentStatus.Sent)]
		public async Task ResendWithCancellation_TransfersCodeReservation_AndLateCancellationPreservesNewCode(
			EdoDocumentStatus status)
		{
			var context = SetupResendWithCancellationContext(123, status, EdoTaskStatus.InCancellation);
			var physicalCode = new TrueMarkIdentificationCode { Id = 53142526, RawCode = "same-cis" };
			var oldCode = new AutoTrueMarkProductCode
			{
				Id = 124436, SourceCode = physicalCode, ResultCode = physicalCode,
				SourceCodeStatus = SourceProductCodeStatus.Accepted
			};
			context.Task.Items.Add(new EdoTaskItem { ProductCode = oldCode });
			var newRequest = new ManualEdoRequest { Id = 456, Order = context.Order };
			TrueMarkProductCode newCode = null;
			_manualEdoRequestFactory.Create(context.Uow, context.Order, Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(call =>
				{
					newCode = Assert.Single(call.Arg<IEnumerable<TrueMarkProductCode>>());
					return newRequest;
				});
			var releasedAndFlushed = false;
			context.Uow.Session.When(x => x.Flush()).Do(_ =>
			{
				Assert.Null(oldCode.ResultCode);
				releasedAndFlushed = true;
			});
			context.Uow.When(x => x.Save(newRequest)).Do(_ =>
			{
				Assert.True(releasedAndFlushed); // UPDATE must precede cascading INSERT with unique result_code_id.
				Assert.Same(physicalCode, newCode.ResultCode);
			});

			Assert.True(_edoService.ResendEdoDocumentWithCancellation(123).IsSuccess);
			Assert.Null(oldCode.ResultCode);
			Assert.Same(physicalCode, oldCode.SourceCode);
			Assert.NotSame(oldCode, newCode);
			Assert.Same(physicalCode, newCode.SourceCode);
			Assert.Same(physicalCode, newCode.ResultCode);
			Assert.Equal(SourceProductCodeStatus.New, newCode.SourceCodeStatus);
			Received.InOrder(() =>
			{
				context.Uow.Session.Flush();
				context.Uow.Save(newRequest);
				_edoRequestCreatedEventPublisher.Publish(context.Uow, 456, "Ручная переотправка документов ЭДО");
				context.Uow.Commit();
			});

			_uow.Session.GetAsync<OrderEdoDocument>(204, Arg.Any<CancellationToken>())
				.Returns(new OrderEdoDocument { DocumentTaskId = 123 });
			_uow.Session.GetAsync<OrderEdoTask>(123, Arg.Any<CancellationToken>()).Returns(context.Task);
			await _edoCancellationService.AcceptOrderTaskCancellation(204, CancellationToken.None);
			Assert.Equal(EdoTaskStatus.Cancelled, context.Task.Status);
			Assert.Same(physicalCode, newCode.ResultCode);
		}

		[Fact]
		public void ResendWithCancellation_DoesNotReleaseResultThatIsNotCopied()
		{
			var context = SetupResendWithCancellationContext(123, EdoDocumentStatus.InProgress, EdoTaskStatus.InCancellation);
			var source = new TrueMarkIdentificationCode { Id = 1 };
			var replacement = new TrueMarkIdentificationCode { Id = 2 };
			var oldCode = new AutoTrueMarkProductCode { SourceCode = source, ResultCode = replacement };
			context.Task.Items.Add(new EdoTaskItem { ProductCode = oldCode });
			TrueMarkProductCode newCode = null;
			_manualEdoRequestFactory.Create(context.Uow, context.Order, Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(call =>
				{
					newCode = Assert.Single(call.Arg<IEnumerable<TrueMarkProductCode>>());
					return new ManualEdoRequest { Id = 456, Order = context.Order };
				});

			Assert.True(_edoService.ResendEdoDocumentWithCancellation(123).IsSuccess);
			Assert.Same(replacement, oldCode.ResultCode);
			Assert.Same(source, newCode.SourceCode);
			Assert.Null(newCode.ResultCode);
			context.Uow.Session.DidNotReceive().Flush();
		}

		[Fact]
		public void ResendWithCancellation_WhenOtherRequestExists_DoesNotReleaseCode()
		{
			var context = SetupResendWithCancellationContext(123, EdoDocumentStatus.InProgress, EdoTaskStatus.InCancellation);
			var physicalCode = new TrueMarkIdentificationCode { Id = 1 };
			var oldCode = new AutoTrueMarkProductCode { SourceCode = physicalCode, ResultCode = physicalCode };
			context.Task.Items.Add(new EdoTaskItem { ProductCode = oldCode });
			_edoRequestRepository.GetCount(context.Uow, Arg.Any<Expression<Func<FormalEdoRequest, bool>>>()).Returns(1);

			Assert.True(_edoService.ResendEdoDocumentWithCancellation(123).IsFailure);
			Assert.Same(physicalCode, oldCode.ResultCode);
			_manualEdoRequestFactory.DidNotReceiveWithAnyArgs().Create(default, default, default);
			context.Uow.Session.DidNotReceive().Flush();
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void ResendWithCancellation_RechecksRequestsAfterCancellationCommit(bool concurrentRequest)
		{
			var context = SetupResendWithCancellationContext(123, EdoDocumentStatus.InProgress);
			context.Uow.Session.GetAsync<EdoTask>(123, Arg.Any<CancellationToken>()).Returns(context.Task);
			_edoCancellationValidator.CanCancelEdoTask(context.Task).Returns(true);
			var query = Substitute.For<IQueryOver<OrderEdoDocument, OrderEdoDocument>>();
			context.Uow.Session.QueryOver<OrderEdoDocument>().Returns(query);
			query.Where(Arg.Any<Expression<Func<OrderEdoDocument, bool>>>()).Returns(query);
			query.SingleOrDefaultAsync(Arg.Any<CancellationToken>())
				.Returns(new OrderEdoDocument { DocumentTaskId = 123, Status = EdoDocumentStatus.InProgress });
			_edoRequestRepository.GetCount(context.Uow, Arg.Any<Expression<Func<FormalEdoRequest, bool>>>())
				.Returns(0, concurrentRequest ? 1 : 0);
			_manualEdoRequestFactory.Create(context.Uow, context.Order, Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(new ManualEdoRequest { Id = 456, Order = context.Order });

			var result = _edoService.ResendEdoDocumentWithCancellation(123);

			Assert.Equal(!concurrentRequest, result.IsSuccess);
			Received.InOrder(() =>
			{
				context.Uow.CommitAsync(Arg.Any<CancellationToken>());
				context.Uow.Session.Refresh(context.Task, LockMode.Upgrade);
			});
			_edoRequestRepository.Received(2).GetCount(context.Uow, Arg.Any<Expression<Func<FormalEdoRequest, bool>>>());
			if(concurrentRequest)
			{
				_manualEdoRequestFactory.DidNotReceiveWithAnyArgs().Create(default, default, default);
				_edoRequestCreatedEventPublisher.DidNotReceiveWithAnyArgs().Publish(default, default, default);
			}
		}

		[Fact]
		public void ResendWithCancellation_RejectsPendingRequestWithoutTask()
		{
			var context = SetupResendWithCancellationContext(123, EdoDocumentStatus.InProgress, EdoTaskStatus.InCancellation);
			var pendingRequest = new ManualEdoRequest { Order = context.Order };
			_edoRequestRepository.GetCount(context.Uow, Arg.Any<Expression<Func<FormalEdoRequest, bool>>>())
				.Returns(call => call.Arg<Expression<Func<FormalEdoRequest, bool>>>().Compile()(pendingRequest) ? 1 : 0);

			Assert.True(_edoService.ResendEdoDocumentWithCancellation(123).IsFailure);
			_manualEdoRequestFactory.DidNotReceiveWithAnyArgs().Create(default, default, default);
		}

		[Fact]
		public void ResendWithCancellation_WhenSavingRequestFails_DoesNotCommitOrPublish()
		{
			var context = SetupResendWithCancellationContext(123, EdoDocumentStatus.InProgress, EdoTaskStatus.InCancellation);
			var code = new TrueMarkIdentificationCode { Id = 1 };
			context.Task.Items.Add(new EdoTaskItem
			{
				ProductCode = new AutoTrueMarkProductCode { SourceCode = code, ResultCode = code }
			});
			var request = new ManualEdoRequest { Id = 456, Order = context.Order };
			_manualEdoRequestFactory.Create(context.Uow, context.Order, Arg.Any<IEnumerable<TrueMarkProductCode>>())
				.Returns(request);
			context.Uow.When(x => x.Save(request)).Do(_ => throw new InvalidOperationException("save failed"));

			Assert.Throws<InvalidOperationException>(() => _edoService.ResendEdoDocumentWithCancellation(123));
			context.Uow.Session.Received(1).Flush();
			context.Uow.DidNotReceive().Commit();
			context.Uow.Received().Dispose();
			_edoRequestCreatedEventPublisher.DidNotReceiveWithAnyArgs().Publish(default, default, default);
		}

		private (IUnitOfWork Uow, DocumentEdoTask Task, OrderEntity Order) SetupResendWithCancellationContext(
			int taskId,
			EdoDocumentStatus documentStatus,
			EdoTaskStatus taskStatus = EdoTaskStatus.InProgress)
		{
			var order = new OrderEntity
			{
				Id = 30,
				OrderStatus = OrderStatus.NewOrder
			};
			var task = CreateDocumentEdoTask(taskId, order);
			task.Status = taskStatus;
			var document = new OrderEdoDocument
			{
				DocumentTaskId = taskId,
				DocumentType = EdoDocumentType.UPD,
				Status = documentStatus
			};
			var uow = Substitute.For<IUnitOfWork>();
			var transactionOpened = false;
			uow.When(x => x.OpenTransaction()).Do(_ => transactionOpened = true);
			uow.Session.Get<OrderEdoTask>(taskId).Returns(task);
			uow.Session.Get<DocumentEdoTask>(taskId).Returns(task);
			uow.Session.Get<OrderEdoTask>(taskId, LockMode.Upgrade).Returns(_ =>
			{
				Assert.True(transactionOpened);
				return task;
			});
			_edoRepository.GetOrderEdoDocumentByTaskId(uow, taskId).Returns(document);
			_uowFactory.CreateWithoutRoot(Arg.Any<string>()).ReturnsForAnyArgs(uow);
			_userService.GetCurrentUser().Returns(new UserBase { Name = "Тестовый пользователь" });

			return (uow, task, order);
		}

		private static DocumentEdoTask CreateDocumentEdoTask(int taskId, OrderEntity order)
		{
			return new DocumentEdoTask
			{
				Id = taskId,
				FormalEdoRequest = new PrimaryEdoRequest
				{
					Order = order
				}
			};
		}

		private void SetupUowFactoryForDocumentEdoTask(
			DocumentEdoTask edoTask,
			IEnumerable<EdoResendAfterTrueMarkCancellationRequest> cancellationRequests = null,
			IEnumerable<WithdrawalEdoRequest> withdrawalRequests = null,
			IEnumerable<TrueMarkDocument> trueMarkDocuments = null)
		{
			var existingCancellationRequests = cancellationRequests
				?? Array.Empty<EdoResendAfterTrueMarkCancellationRequest>();
			var existingWithdrawalRequests = withdrawalRequests ?? Array.Empty<WithdrawalEdoRequest>();
			var existingTrueMarkDocuments = trueMarkDocuments ?? Array.Empty<TrueMarkDocument>();

			_edoRepository.GetWithdrawalTaskIdsForBaseTask(Arg.Any<IUnitOfWork>(), edoTask.Id)
				.Returns(existingWithdrawalRequests.Select(x => x.Task.Id).ToArray());
			_edoRepository.GetSuccessfulWithdrawalDocumentsForTask(Arg.Any<IUnitOfWork>(), edoTask.Id, Arg.Any<int>())
				.Returns(existingTrueMarkDocuments.ToArray());

			_uowFactory.CreateWithoutRoot(Arg.Any<string>())
				.ReturnsForAnyArgs(_ =>
				{
					var uow = Substitute.For<IUnitOfWork>();
					var transactionOpened = false;
					uow.When(x => x.OpenTransaction()).Do(_ => transactionOpened = true);
					uow.Session.Get<OrderEdoTask>(edoTask.Id, LockMode.Upgrade).Returns(_ =>
					{
						Assert.True(transactionOpened);
						return edoTask;
					});
					uow.Session.Get<OrderEdoTask>(edoTask.Id).Returns(edoTask);
					uow.Session.Get<DocumentEdoTask>(edoTask.Id).Returns(edoTask);
					uow.GetAll<EdoResendAfterTrueMarkCancellationRequest>()
						.Returns(existingCancellationRequests.AsQueryable());
					return uow;
				});
		}

		[Fact]
		public async Task ResendNewEdoTask_WhenDocumentTaskIsNew_PublishesDocumentCreatedEvent()
		{
			var task = new DocumentEdoTask
			{
				Id = 123,
				Status = EdoTaskStatus.New,
				Stage = DocumentEdoTaskStage.New,
				DocumentType = EdoDocumentType.UPD
			};
			SetupUowFactoryForOrderEdoTask(task);

			var result = _edoService.ResendNewEdoTask(task.Id);

			Assert.True(result.IsSuccess);
			await _bus.Received(1).Publish(
				Arg.Is<DocumentTaskCreatedEvent>(x => x.Id == task.Id),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task ResendNewEdoTask_WhenDocumentIsBill_ReturnsFailureWithoutPublishing()
		{
			var task = new DocumentEdoTask
			{
				Id = 124,
				Status = EdoTaskStatus.New,
				Stage = DocumentEdoTaskStage.New,
				DocumentType = EdoDocumentType.Bill
			};
			SetupUowFactoryForOrderEdoTask(task);

			var result = _edoService.ResendNewEdoTask(task.Id);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, x => x.Code == "EdoTaskResendIsNotSupported");
			await _bus.DidNotReceive().Publish(
				Arg.Any<DocumentTaskCreatedEvent>(),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task ResendNewEdoTask_WhenSaveCodesTaskIsNew_PublishesSaveCodesCreatedEvent()
		{
			var task = new SaveCodesEdoTask
			{
				Id = 124,
				Status = EdoTaskStatus.New
			};
			SetupUowFactoryForOrderEdoTask(task);

			var result = _edoService.ResendNewEdoTask(task.Id);

			Assert.True(result.IsSuccess);
			await _bus.Received(1).Publish(
				Arg.Is<SaveCodesTaskCreatedEvent>(x => x.EdoTaskId == task.Id),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public void ResendNewEdoTask_WhenTaskIsNotNew_ReturnsFailure()
		{
			var task = new DocumentEdoTask
			{
				Id = 125,
				Status = EdoTaskStatus.InProgress,
				Stage = DocumentEdoTaskStage.New
			};
			SetupUowFactoryForOrderEdoTask(task);

			var result = _edoService.ResendNewEdoTask(task.Id);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, x => x.Code == "EdoTaskIsNotNew");
		}

		[Fact]
		public void ResendNewEdoTask_WhenReceiptStageIsNotNew_ReturnsFailure()
		{
			var task = new ReceiptEdoTask
			{
				Id = 126,
				Status = EdoTaskStatus.New,
				ReceiptStatus = EdoReceiptStatus.Sending
			};
			SetupUowFactoryForOrderEdoTask(task);

			var result = _edoService.ResendNewEdoTask(task.Id);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, x => x.Code == "EdoTaskResendIsNotSupported");
		}

		[Fact]
		public async Task ResendNewEdoTask_WhenTaskTypeIsNotSupported_ReturnsFailureWithoutPublishing()
		{
			var task = new WithdrawalEdoTask
			{
				Id = 127,
				Status = EdoTaskStatus.New
			};
			SetupUowFactoryForOrderEdoTask(task);

			var result = _edoService.ResendNewEdoTask(task.Id);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, x => x.Code == "EdoTaskResendIsNotSupported");
			await _bus.DidNotReceive().Publish(
				Arg.Any<WithdrawalTaskCreatedEvent>(),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task ResendStaleNewTasks_WhenRepositoryReturnsTasks_PublishesEventsForBatch()
		{
			var maxCreationTime = DateTime.Now.AddMinutes(-10);
			var tasks = new List<OrderEdoTask>
			{
				new ReceiptEdoTask
				{
					Id = 127,
					Problems = new ObservableList<EdoTaskProblem>(),
					Status = EdoTaskStatus.New,
					ReceiptStatus = EdoReceiptStatus.New
				},
				new TenderEdoTask
				{
					Id = 128,
					Problems = new ObservableList<EdoTaskProblem>(),
					Status = EdoTaskStatus.New,
					Stage = TenderEdoTaskStage.New
				}
			};

			_edoRepository.GetStaleNewEdoTasks(
				Arg.Any<IUnitOfWork>(),
				Arg.Any<DateTime>(),
				Arg.Any<int>(),
				Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IList<OrderEdoTask>>(tasks));

			var service = new NewEdoTasksResendService(
				Substitute.For<ILogger<NewEdoTasksResendService>>(),
				_uowFactory,
				_edoRepository,
				_orderEdoTaskCreatedEventPublisher);

			var count = await service.ResendStaleNewTasks(maxCreationTime, 100);

			Assert.Equal(tasks.Count, count);
			await _bus.Received(1).Publish(
				Arg.Is<ReceiptTaskCreatedEvent>(x => x.ReceiptEdoTaskId == 127),
				Arg.Any<CancellationToken>());
			await _bus.Received(1).Publish(
				Arg.Is<TenderTaskCreatedEvent>(x => x.TenderEdoTaskId == 128),
				Arg.Any<CancellationToken>());
		}

		[Fact]
		public async Task ResendStaleNewTasks_WhenRepositoryReturnsBill_SkipsIt()
		{
			var maxCreationTime = DateTime.Now.AddMinutes(-10);
			var billTask = new DocumentEdoTask
			{
				Id = 129,
				Status = EdoTaskStatus.New,
				Stage = DocumentEdoTaskStage.New,
				DocumentType = EdoDocumentType.Bill
			};

			_edoRepository.GetStaleNewEdoTasks(
				Arg.Any<IUnitOfWork>(),
				Arg.Any<DateTime>(),
				Arg.Any<int>(),
				Arg.Any<CancellationToken>())
				.Returns(Task.FromResult<IList<OrderEdoTask>>(new[] { billTask }));

			var service = new NewEdoTasksResendService(
				Substitute.For<ILogger<NewEdoTasksResendService>>(),
				_uowFactory,
				_edoRepository,
				_orderEdoTaskCreatedEventPublisher);

			var count = await service.ResendStaleNewTasks(maxCreationTime, 100);

			Assert.Equal(0, count);
			await _bus.DidNotReceive().Publish(
				Arg.Any<DocumentTaskCreatedEvent>(),
				Arg.Any<CancellationToken>());
		}

		private void SetupUowFactoryForOrderEdoTask(OrderEdoTask edoTask)
		{
			_uowFactory.CreateWithoutRoot(Arg.Any<string>())
				.ReturnsForAnyArgs(x => {
					var uow = Substitute.For<IUnitOfWork>();
					uow.Session.Get<OrderEdoTask>(edoTask.Id).Returns(edoTask);
					return uow;
				});
		}

		private void SetupUowFactoryForReceiptEdoTask(ReceiptEdoTask receiptTask)
		{
			var taskId = receiptTask.Id;

			_uowFactory.CreateWithoutRoot(Arg.Any<string>())
				.ReturnsForAnyArgs(x => {
					var uow = Substitute.For<IUnitOfWork>();
					uow.Session.Get<ReceiptEdoTask>(taskId).Returns(receiptTask);
					return uow;
				});
		}

		private void SetupUowFactoryForReceiptEdoTaskWithRequest(ReceiptEdoTask receiptTask)
		{
			var taskId = receiptTask.Id;

			_uowFactory.CreateWithoutRoot(Arg.Any<string>())
				.ReturnsForAnyArgs(x => {
					var uow = Substitute.For<IUnitOfWork>();
					uow.Session.Get<ReceiptEdoTask>(taskId).Returns(receiptTask);
					uow.Session.Query<ManualEdoRequest>().Returns(new List<ManualEdoRequest>().AsQueryable());
					uow.SaveAsync(Arg.Any<object>(), cancellationToken: Arg.Any<CancellationToken>())
						.Returns(Task.CompletedTask);
					uow.CommitAsync(Arg.Any<CancellationToken>())
						.Returns(Task.CompletedTask);

					return uow;
				});
		}

		[Theory]
		[InlineData(EdoDiscrepancyState.None)]
		[InlineData(EdoDiscrepancyState.Resolved)]
		public void ResendDocumentWithDiscrepancy_WhenDiscrepancyIsNotActive_ReturnsFailureWithoutCommit(
			EdoDiscrepancyState discrepancyState)
		{
			var context = SetupDiscrepancyContext(EdoDocFlowStatus.CompletedWithDivergences, discrepancyState);

			var result = _edoService.ResendDocumentWithDiscrepancy(context.Uow, context.Node);

			Assert.True(result.IsFailure);
			Assert.Contains(result.Errors, x => x.Code == EdoErrors.DiscrepancyAlreadyResolved.Code);
			Assert.Equal(discrepancyState, context.Document.DiscrepancyState);
			Assert.Equal(EdoTaskStatus.InProgress, context.Task.Status);
			context.Uow.DidNotReceive().Commit();
		}

		[Fact]
		public void ResendDocumentWithDiscrepancy_WhenDiscrepancyIsActive_ResolvesDiscrepancyAndCancelsTask()
		{
			var context = SetupDiscrepancyContext(EdoDocFlowStatus.CompletedWithDivergences, EdoDiscrepancyState.Active);

			var result = _edoService.ResendDocumentWithDiscrepancy(context.Uow, context.Node);

			Assert.True(result.IsSuccess);
			Assert.Equal(EdoDiscrepancyState.Resolved, context.Document.DiscrepancyState);
			Assert.Equal(EdoDocumentStatus.CompletedWithDivergences, context.Document.Status);
			Assert.Null(context.Document.CancellationRequestTime);
			Assert.Equal(EdoTaskStatus.Cancelled, context.Task.Status);
			context.Uow.Session.Received(1).Refresh(context.Document, LockMode.Upgrade);
			_bus.DidNotReceive().Publish(
				Arg.Any<AcceptingWaitingForCancellationDocflowEvent>(), Arg.Any<CancellationToken>());
			context.Uow.Received(1).Commit();
		}

		[Fact]
		public void ResendDocumentWithDiscrepancy_WhenClientRequestedCancellation_AcceptsCancellationWithoutCancellingDocument()
		{
			var context = SetupDiscrepancyContext(EdoDocFlowStatus.WaitingForCancellation, EdoDiscrepancyState.Active);

			var result = _edoService.ResendDocumentWithDiscrepancy(context.Uow, context.Node);

			Assert.True(result.IsSuccess);
			Assert.Equal(EdoDiscrepancyState.Resolved, context.Document.DiscrepancyState);
			// Аннулирование зафиксирует обработчик статусов, когда его подтвердит Такском
			Assert.Equal(EdoDocumentStatus.WaitingForCancellation, context.Document.Status);
			Assert.NotNull(context.Document.CancellationRequestTime);
			_bus.Received(1).Publish(
				Arg.Any<AcceptingWaitingForCancellationDocflowEvent>(), Arg.Any<CancellationToken>());
			context.Uow.Received(1).Commit();
		}

		[Fact]
		public void ResendDocumentWithDiscrepancy_WhenCalledTwice_ResolvesDiscrepancyOnlyOnce()
		{
			var context = SetupDiscrepancyContext(EdoDocFlowStatus.NotAccepted, EdoDiscrepancyState.Active);

			var firstResult = _edoService.ResendDocumentWithDiscrepancy(context.Uow, context.Node);
			var secondResult = _edoService.ResendDocumentWithDiscrepancy(context.Uow, context.Node);

			Assert.True(firstResult.IsSuccess);
			Assert.True(secondResult.IsFailure);
			Assert.Contains(secondResult.Errors, x => x.Code == EdoErrors.DiscrepancyAlreadyResolved.Code);
			context.Uow.Received(1).Commit();
		}

		private (IUnitOfWork Uow, EdoDiscrepancyNode Node, OrderEdoDocument Document, DocumentEdoTask Task) SetupDiscrepancyContext(
			EdoDocFlowStatus taxcomStatus,
			EdoDiscrepancyState discrepancyState)
		{
			const int orderId = 30;
			const int taskId = 123;
			const int documentId = 204;

			var organization = Substitute.For<OrganizationEntity>();
			organization.TaxcomEdoSettings.Returns(new TaxcomEdoSettings { EdoAccount = "seller-edo-account" });
			var order = new OrderEntity
			{
				Id = orderId,
				Contract = new CounterpartyContractEntity { Organization = organization }
			};
			var task = new DocumentEdoTask
			{
				Id = taskId,
				Status = EdoTaskStatus.InProgress
			};
			var request = new PrimaryEdoRequest
			{
				Order = order,
				Task = task
			};
			var document = new OrderEdoDocument
			{
				Id = documentId,
				DocumentTaskId = taskId,
				Status = taxcomStatus.ToString().TryParseAsEnum<EdoDocumentStatus>().Value,
				DiscrepancyState = discrepancyState
			};
			var node = new EdoDiscrepancyNode
			{
				OrderId = orderId,
				DocumentEdoTaskId = taskId,
				ErpDocflowId = documentId,
				TaxcomDocflowId = Guid.NewGuid(),
				TaxcomDocflowStatus = taxcomStatus
			};

			var uow = Substitute.For<IUnitOfWork>();
			uow.Session.Get<OrderEntity>(orderId).Returns(order);
			uow.Session.Get<OrderEdoTask>(taskId).Returns(task);
			uow.Session.Get<OrderEdoDocument>(documentId).Returns(document);
			uow.GetAll<FormalEdoRequest>().Returns(_ => new FormalEdoRequest[] { request }.AsQueryable());

			return (uow, node, document, task);
		}
	}
}
