using Edo.Contracts.Messages.Events;
using Edo.InformalOrderDocuments.Factories;
using Edo.Problems;
using Edo.Problems.Custom.Sources;
using EdoService.Library.Services;
using MassTransit;
using Microsoft.Extensions.Logging;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using QS.Print;
using QS.Report;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;

namespace Edo.InformalOrderDocuments.Handlers
{
	/// <summary>
	/// Обработчик задачи ЭДО документа заказа
	/// </summary>
	public class OrderDocumentEdoTaskHandler : IDisposable
	{
		private readonly IUnitOfWork _uow;
		private readonly IInformalOrderDocumentHandlerFactory _handlerFactory;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly ILogger<OrderDocumentEdoTaskHandler> _logger;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly IBillEdoDocumentFactory _billEdoDocumentFactory;
		private readonly IBillEdoDocumentInfoFactory _billEdoDocumentInfoFactory;
		private readonly IBillEdoDocumentFileStorageService _billFileStorageService;
		private readonly IPrintableDocumentSaver _printableDocumentSaver;

		public OrderDocumentEdoTaskHandler(
			IUnitOfWork uow,
			IInformalOrderDocumentHandlerFactory handlerFactory,
			IPublishEndpoint publishEndpoint,
			ILogger<OrderDocumentEdoTaskHandler> logger,
			EdoProblemRegistrar edoProblemRegistrar,
			IBillEdoDocumentFactory billEdoDocumentFactory,
			IBillEdoDocumentInfoFactory billEdoDocumentInfoFactory,
			IBillEdoDocumentFileStorageService billFileStorageService,
			IPrintableDocumentSaver printableDocumentSaver
			)
		{
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_handlerFactory = handlerFactory ?? throw new ArgumentNullException(nameof(handlerFactory));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_billEdoDocumentFactory = billEdoDocumentFactory ?? throw new ArgumentNullException(nameof(billEdoDocumentFactory));
			_billEdoDocumentInfoFactory = billEdoDocumentInfoFactory ?? throw new ArgumentNullException(nameof(billEdoDocumentInfoFactory));
			_billFileStorageService = billFileStorageService ?? throw new ArgumentNullException(nameof(billFileStorageService));
			_printableDocumentSaver = printableDocumentSaver ?? throw new ArgumentNullException(nameof(printableDocumentSaver));
		}

		/// <summary>
		/// Обработка новой задачи ЭДО документа заказа
		/// </summary>
		/// <param name="orderDocumentEdoTaskId">Идентификатор задачи ЭДО</param>
		/// <param name="cancellationToken">Токен отмены</param>
		public async Task HandleNew(int orderDocumentEdoTaskId, CancellationToken cancellationToken)
		{
			var informalEdoRequest = await _uow.Session.Query<InformalEdoRequest>()
				.Where(x => x.Task.Id == orderDocumentEdoTaskId)
				.FirstOrDefaultAsync(cancellationToken: cancellationToken);

			if(informalEdoRequest == null)
			{
				_logger.LogWarning("Заявка на неформальный ЭДО для задачи с идентификатором {TaskId} не найдена.",
					   orderDocumentEdoTaskId);
				return;
			}

			var edoTask = informalEdoRequest.Task;
			if(edoTask == null)
			{
				_logger.LogWarning("Задача с идентификатором ЭДО №{TaskId} не найдена.",
					   orderDocumentEdoTaskId);
				return;
			}

			// Повторная доставка события: документ по задаче уже создан и отправлен
			if(edoTask.Status != EdoTaskStatus.New)
			{
				_logger.LogWarning("Задача ЭДО №{TaskId} уже в статусе {TaskStatus}, повторное событие создания задачи пропущено",
					edoTask.Id,
					edoTask.Status);
				return;
			}

			if(informalEdoRequest.IsBill)
			{
				await HandleBill(informalEdoRequest, edoTask, cancellationToken);
				return;
			}

			await HandleOrderDocument(informalEdoRequest, edoTask, cancellationToken);
		}

		private async Task HandleBill(
			InformalEdoRequest informalEdoRequest,
			OrderDocumentEdoTask edoTask,
			CancellationToken cancellationToken)
		{
			var billDocument = await _uow.Session.Query<BillEdoDocument>()
				.Where(x => x.OrderDocumentTaskId == edoTask.Id)
				.OrderByDescending(x => x.Id)
				.FirstOrDefaultAsync(cancellationToken);

			byte[] pdf;
			if(billDocument == null)
			{
				pdf = CreateBillPdf(informalEdoRequest);

				billDocument = await _billEdoDocumentFactory.CreateAsync(_uow, informalEdoRequest, pdf, cancellationToken);
				billDocument.OrderDocumentTaskId = edoTask.Id;

				await _uow.SaveAsync(billDocument, cancellationToken: cancellationToken);
				await _uow.CommitAsync(cancellationToken);
			}
			else
			{
				pdf = await _billFileStorageService.GetAsync(billDocument.FileId, cancellationToken);

				if(pdf == null || pdf.Length == 0)
				{
					pdf = CreateBillPdf(informalEdoRequest);
					await _billFileStorageService.SaveAsync(billDocument.FileId, pdf, cancellationToken);
				}
			}

			if(pdf == null || pdf.Length == 0)
			{
				throw new InvalidOperationException($"PDF счета заявки №{informalEdoRequest.Id} пустой");
			}

			var edoDocument = await _uow.Session.Query<OutgoingInformalEdoDocument>()
				.Where(x => x.InformalDocumentTaskId == edoTask.Id)
				.OrderByDescending(x => x.Id)
				.FirstOrDefaultAsync(cancellationToken);

			if(edoDocument == null)
			{
				edoDocument = CreateInformalDocument(edoTask.Id);
				edoTask.Status = EdoTaskStatus.InProgress;
				await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
				await _uow.SaveAsync(edoDocument, cancellationToken: cancellationToken);
				await _uow.CommitAsync(cancellationToken);
			}
			else if(edoDocument.Status == EdoDocumentStatus.Error
				|| edoDocument.Status == EdoDocumentStatus.Cancelled)
			{
				edoDocument.Status = EdoDocumentStatus.NotStarted;
				await _uow.SaveAsync(edoDocument, cancellationToken: cancellationToken);
				await _uow.CommitAsync(cancellationToken);
			}
			else if(edoDocument.Status != EdoDocumentStatus.NotStarted)
			{
				return;
			}

			billDocument.OutgoingDocumentId = edoDocument.Id;
			await _uow.SaveAsync(billDocument, cancellationToken: cancellationToken);

			var documentInfo = _billEdoDocumentInfoFactory.Create(billDocument, pdf);

			await _publishEndpoint.Publish(new InformalOrderDocumentSendEvent
			{
				DocumentId = edoDocument.Id,
				BillDocumentId = billDocument.Id,
				DocumentInfo = documentInfo
			}, cancellationToken);

			await _uow.CommitAsync(cancellationToken);
		}

		private byte[] CreateBillPdf(InformalEdoRequest informalEdoRequest)
		{
			IPrintableRDLDocument printableDocument;

			switch(informalEdoRequest)
			{
				case BillWithoutShipmentForDebtEdoRequest _:
					printableDocument = _uow.GetById<OrderWithoutShipmentForDebt>(informalEdoRequest.SourceDocumentId.Value);
					break;
				case BillWithoutShipmentForAdvancePaymentEdoRequest _:
					printableDocument = _uow.GetById<OrderWithoutShipmentForAdvancePayment>(informalEdoRequest.SourceDocumentId.Value);
					break;
				case BillWithoutShipmentForPaymentEdoRequest _:
					printableDocument = _uow.GetById<OrderWithoutShipmentForPayment>(informalEdoRequest.SourceDocumentId.Value);
					break;
				default:
					if(informalEdoRequest.Order == null)
					{
						throw new InvalidOperationException($"У заявки счета №{informalEdoRequest.Id} не указан заказ");
					}

					var order = _uow.GetById<Order>(informalEdoRequest.Order.Id);
					var orderDocument = order?.OrderDocuments
						.FirstOrDefault(x => x.Id == informalEdoRequest.SourceDocumentId);

					printableDocument = orderDocument as IPrintableRDLDocument;
					break;
			}

			if(printableDocument == null)
			{
				throw new InvalidOperationException(
					$"Не найден печатаемый документ заявки №{informalEdoRequest.Id}");
			}

			if(printableDocument is ISignableDocument signableDocument)
			{
				signableDocument.HideSignature = true;
			}

			return _printableDocumentSaver.SaveToPdf(printableDocument);
		}

		private async Task HandleOrderDocument(
			InformalEdoRequest informalEdoRequest,
			OrderDocumentEdoTask edoTask,
			CancellationToken cancellationToken)
		{
			var order = await _uow.Session.GetAsync<OrderEntity>(informalEdoRequest.Order.Id, cancellationToken);
			if(order == null)
			{
				_logger.LogWarning("Заказ с идентификатором {OrderId} не найден.",
					   informalEdoRequest.Order.Id);
				return;
			}

			try
			{
				var handler = _handlerFactory.GetHandler(informalEdoRequest.OrderDocumentType);

				var orderDocument = order.OrderDocuments
					.FirstOrDefault(doc => doc.Type == informalEdoRequest.OrderDocumentType);

				if(orderDocument == null)
				{
					_logger.LogWarning("Документ типа {DocumentType} для заказа №{OrderId} не найден.",
						informalEdoRequest.OrderDocumentType,
						order.Id);
					return;
				}

				var result = await handler.ProcessDocumentAsync(order, orderDocument.Id, cancellationToken);

				await SendDocument(edoTask, result, cancellationToken);

			}
			catch(Exception ex)
			{
				_logger.LogError(ex,
					 "Ошибка при обработке задачи EDO документа заказа №{OrderId}, тип документа {DocumentType}.",
					 order.Id,
					 informalEdoRequest.OrderDocumentType);
				throw;
			}
		}

		private async Task SendDocument(OrderDocumentEdoTask edoTask, TaxcomEdo.Contracts.Documents.OrderDocumentFileData fileData, CancellationToken cancellationToken)
		{
			var edoDocument = await _uow.Session.Query<OutgoingInformalEdoDocument>()
				.Where(x => x.InformalDocumentTaskId == edoTask.Id)
				.OrderByDescending(x => x.Id)
				.FirstOrDefaultAsync(cancellationToken);

			if(edoDocument == null)
			{
				edoDocument = CreateInformalDocument(edoTask.Id);
				edoTask.Status = EdoTaskStatus.InProgress;
				await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
				await _uow.SaveAsync(edoDocument, cancellationToken: cancellationToken);
				await _uow.CommitAsync(cancellationToken);
			}
			else if(edoDocument.Status != EdoDocumentStatus.NotStarted)
			{
				return;
			}

			await _publishEndpoint.Publish(new InformalDocumentFileDataSendEvent
			{
				DocumentId = edoDocument.Id,
				FileData = fileData
			}, cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		private OutgoingInformalEdoDocument CreateInformalDocument(int edoTaskId)
		{
			var edoDocument = new OutgoingInformalEdoDocument
			{
				InformalDocumentTaskId = edoTaskId,
				Status = EdoDocumentStatus.NotStarted,
				EdoType = EdoType.Taxcom,
				DocumentType = EdoDocumentType.InformalOrderDocument,
				Type = OutgoingEdoDocumentType.InformalOrderDocument
			};

			return edoDocument;
		}

		/// <summary>
		/// Обработка принятого документа заказа
		/// </summary>
		/// <param name="documentId"></param>
		/// <param name="cancellationToken"></param>
		/// <returns></returns>
		public async Task HandleAccepted(int documentId, CancellationToken cancellationToken)
		{
			var document = await _uow.Session.GetAsync<OutgoingInformalEdoDocument>(documentId, cancellationToken);
			if(document == null)
			{
				_logger.LogWarning("Документ №{DocumentId} не найден.", documentId);
				return;
			}

			var edoTask = await _uow.Session.GetAsync<OrderDocumentEdoTask>(document.InformalDocumentTaskId, cancellationToken);
			if(edoTask == null)
			{
				_logger.LogWarning("Задача ЭДО №{DocumentEdoTaskId} не найдена.", document.InformalDocumentTaskId);
				return;
			}

			edoTask.Status = EdoTaskStatus.Completed;

			await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
			await _uow.CommitAsync(cancellationToken);
		}

		/// <summary>
		/// Обработка проблемы с документом заказа
		/// </summary>
		/// <param name="documentId"></param>
		/// <param name="cancellationToken"></param>
		/// <returns></returns>
		public async Task HandleProblem(int documentId, CancellationToken cancellationToken)
		{
			_uow.OpenTransaction();

			var document = await _uow.Session.GetAsync<OutgoingInformalEdoDocument>(documentId, cancellationToken);

			if(document == null)
			{
				_logger.LogError("При обработке отмены документа №{DocumentId} не найден документ.", documentId);
			}

			var documentTask = await _uow.Session.GetAsync<OrderDocumentEdoTask>(document.InformalDocumentTaskId, cancellationToken);

			await _edoProblemRegistrar.RegisterCustomProblem<DocflowCouldNotBeCompleted>(
				documentTask, cancellationToken, "Возникла проблема с документооборотом, не завершился на стороне ЭДО провайдера");
		}

		/// <summary>
		/// Обработка аннулированого документа заказа
		/// </summary>
		/// <param name="documentId"></param>
		/// <param name="cancellationToken"></param>
		/// <returns></returns>
		public async Task HandleCancelled(int documentId, CancellationToken cancellationToken)
		{
			_uow.OpenTransaction();

			var document = await _uow.Session.GetAsync<OutgoingInformalEdoDocument>(documentId, cancellationToken);

			if(document == null)
			{
				_logger.LogError("При обработке отмены документа №{DocumentId} не найден документ.", documentId);
			}

			var documentTask = await _uow.Session.GetAsync<OrderDocumentEdoTask>(document.InformalDocumentTaskId, cancellationToken);

			if(!string.IsNullOrEmpty(documentTask.CancellationReason))
			{
				documentTask.ProcessTaskCancellation(EdoTaskStatus.Cancelled, documentTask.CancellationReason);
				documentTask.EndTime = DateTime.Now;
				await _uow.SaveAsync(documentTask, cancellationToken: cancellationToken);
				await _uow.CommitAsync(cancellationToken);
				return;
			}

			await _edoProblemRegistrar.RegisterCustomProblem<DocflowCouldNotBeCompleted>(
				documentTask, cancellationToken, "Документооборот был отменен");
		}

		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
