using Edo.Contracts.Messages.Dto;
using Edo.Contracts.Messages.Events;
using Edo.Docflow.Factories;
using MassTransit;
using Microsoft.Extensions.Logging;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TaxcomEdo.Contracts.Documents;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Rules.Edo;

namespace Edo.Docflow
{
	public class DocflowSendHandler : IDisposable
	{
		private readonly ILogger<DocflowSendHandler> _logger;
		private readonly TransferOrderUpdInfoFactory _transferOrderUpdInfoFactory;
		private readonly OrderUpdInfoFactory _orderUpdInfoFactory;
		private readonly IPaymentRepository _paymentRepository;
		private readonly IEdoRepository _edoRepository;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly IUnitOfWork _uow;
		private readonly IInformalOrderDocumentHandlerFactory _documentHandlerFactory;

		public DocflowSendHandler(
			ILogger<DocflowSendHandler> logger,
			IUnitOfWork uow,
			TransferOrderUpdInfoFactory transferOrderUpdInfoFactory,
			OrderUpdInfoFactory orderUpdInfoFactory,
			IPaymentRepository paymentRepository,
			IEdoRepository edoRepository,
			IInformalOrderDocumentHandlerFactory informalOrderDocumentHandlerFactory,
			IPublishEndpoint publishEndpoint
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_transferOrderUpdInfoFactory = transferOrderUpdInfoFactory ?? throw new ArgumentNullException(nameof(transferOrderUpdInfoFactory));
			_orderUpdInfoFactory = orderUpdInfoFactory ?? throw new ArgumentNullException(nameof(orderUpdInfoFactory));
			_paymentRepository = paymentRepository ?? throw new ArgumentNullException(nameof(paymentRepository));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_documentHandlerFactory = informalOrderDocumentHandlerFactory ?? throw new ArgumentNullException(nameof(informalOrderDocumentHandlerFactory));
		}

		public async Task SendTransferDocument(int transferDocumentId, CancellationToken cancellationToken)
		{
			var document = await _uow.Session.GetAsync<TransferEdoDocument>(transferDocumentId, cancellationToken);
			if(document is null)
			{
				_logger.LogWarning("Документ {documentId} не найден", transferDocumentId);
				return;
			}

			var isNotValidStatus = _edoRepository.GetInProgressOrCompletedStatuses().Contains(document.Status);
			if(isNotValidStatus)
			{
				_logger.LogError("Документ {documentId} уже в работе, повторно отправить нельзя.");
				return;
			}

			var transferTask = await _uow.Session.GetAsync<TransferEdoTask>(document.TransferTaskId, cancellationToken);
			if(transferTask is null)
			{
				_logger.LogWarning("Задача для документа {documentId} не найдена", transferDocumentId);
				return;
			}

			if(TransferEdoTaskCancellationRule.IsCancelledOrCancelling(transferTask.Status))
			{
				_logger.LogInformation(
					"Отправка документа {DocumentId} пропущена: задача трансфера {TransferTaskId} имеет статус {Status}",
					transferDocumentId, transferTask.Id, transferTask.Status);
				return;
			}

			if(transferTask.Upd == null)
			{
				_logger.LogWarning("В задаче на трансфер Id {TransferTaskId} отсутствует сохранённый УПД", transferTask.Id);
				return;
			}

			var updInfo = await _transferOrderUpdInfoFactory.CreateUniversalTransferDocumentInfo(transferTask, cancellationToken);

			await ResolveEdoTypeAsync(
				document,
				updInfo.Customer?.Organization?.Inn,
				updInfo.Customer?.Organization?.EdoAccountId,
				cancellationToken);

			if(document.EdoType == EdoType.Diadoc)
			{
				await _publishEndpoint.Publish(new DiadocDocflowSendEvent
				{
					EdoAccount = transferTask.Upd.Seller.EdoAccountId,
					EdoOutgoingDocumentId = document.Id,
					ToBoxId = updInfo.Customer?.Organization?.EdoAccountId,
					UpdInfo = updInfo,
					EdoTaskId = transferTask.Id
				});
			}
			else
			{
				await _publishEndpoint.Publish(new TaxcomDocflowSendEvent
				{
					EdoAccount = transferTask.Upd.Seller.EdoAccountId,
					EdoOutgoingDocumentId = document.Id,
					UpdInfo = updInfo,
					EdoTaskId = transferTask.Id
				});
			}
			// Данные не менялись, Commit сохраняет сообщение в outbox
			await _uow.CommitAsync(cancellationToken);
		}

		public async Task SendOrderDocument(int orderDocumentId, CancellationToken cancellationToken)
		{
			var document = await _uow.Session.GetAsync<OrderEdoDocument>(orderDocumentId, cancellationToken);
			if(document is null)
			{
				_logger.LogWarning("Документ {documentId} не найден", orderDocumentId);
				return;
			}

			var isNotValidStatus = _edoRepository.GetInProgressOrCompletedStatuses().Contains(document.Status); 
			if(isNotValidStatus)
			{
				_logger.LogError("Документ {documentId} уже в работе, повторно отправить нельзя.", orderDocumentId);
				return;
			}

			var documentTask = await _uow.Session.GetAsync<DocumentEdoTask>(document.DocumentTaskId, cancellationToken);
			if(documentTask is null)
			{
				_logger.LogWarning("Задача для документа {documentId} не найдена", orderDocumentId);
				return;
			}

			UniversalTransferDocumentInfo updInfo;
			OrganizationEntity sender;

			switch(documentTask.FormalEdoRequest.Type)
			{
				case CustomerEdoRequestType.Order:
					var order = documentTask.FormalEdoRequest.Order;
					var payments = _paymentRepository.GetOrderPayments(_uow, order.Id)
						.Select(payment => payment.GetFirstParentRefundedPaymentOrCurrent())
						.Where(x => order.DeliveryDate.HasValue && x.Date < order.DeliveryDate.Value.AddDays(1))
						.Distinct()
						.ToList();
					
					sender = order.Contract.Organization;
					updInfo = await _orderUpdInfoFactory.CreateUniversalTransferDocumentInfo(documentTask, payments, cancellationToken);
					break;
				case CustomerEdoRequestType.OrderWithoutShipmentForAdvancePayment:
				case CustomerEdoRequestType.OrderWithoutShipmentForDebt:
				case CustomerEdoRequestType.OrderWithoutShipmentForPayment:
					throw new NotImplementedException("Не реализована отправка счетов без отгрузки");
				default:
					throw new InvalidOperationException($"Неизвестный тип заявки {documentTask.FormalEdoRequest.Type}");
			}

			await ResolveEdoTypeAsync(
				document,
				updInfo.Customer?.Organization?.Inn,
				updInfo.Customer?.Organization?.EdoAccountId,
				cancellationToken);

			if(document.EdoType == EdoType.Diadoc)
			{
				await _publishEndpoint.Publish(new DiadocDocflowSendEvent
				{
					EdoAccount = sender.TaxcomEdoSettings?.EdoAccount,
					EdoOutgoingDocumentId = document.Id,
					ToBoxId = updInfo.Customer?.Organization?.EdoAccountId,
					UpdInfo = updInfo,
					EdoTaskId = documentTask.Id
				});
			}
			else
			{
				await _publishEndpoint.Publish(new TaxcomDocflowSendEvent
				{
					EdoAccount = sender.TaxcomEdoSettings.EdoAccount,
					EdoOutgoingDocumentId = document.Id,
					UpdInfo = updInfo,
					EdoTaskId = documentTask.Id
				});
			}
			// Данные не менялись, Commit сохраняет сообщение в outbox
			await _uow.CommitAsync(cancellationToken);
		}

		/// <summary>
		/// Обработка неформализованного документа заказа 
		/// </summary>
		/// <param name="orderDocumentId">Идентификатор не формализованного ЭДО документа</param>
		/// <param name="orderDocumentFileData">Данные отправляемого документа</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns></returns>
		public async Task SendInformalOrderDocument(
			int orderDocumentId,
			OrderDocumentFileData orderDocumentFileData, 
			CancellationToken cancellationToken
		)
		{
			var document = await _uow.Session.GetAsync<OutgoingInformalEdoDocument>(orderDocumentId, cancellationToken);
			if(document is null)
			{
				_logger.LogWarning("Документ {InformalDocumentId} не найден", orderDocumentId);
				return;
			}

			var isNotValidStatus = _edoRepository.GetInProgressOrCompletedStatuses().Contains(document.Status);
			if(isNotValidStatus)
			{
				_logger.LogError("Документ {InformalDocumentId} уже в работе, повторно отправить нельзя.", orderDocumentId);
				return;
			}

			if(orderDocumentFileData.Image is null || orderDocumentFileData.Image.Length == 0)
			{
				_logger.LogWarning("Файл документа {InformalDocumentId} пустой.", orderDocumentId);
				return;
			}

			var informalEdoRequest = await _uow.Session.Query<InformalEdoRequest>()
				.Where(x => x.Task.Id == document.InformalDocumentTaskId)
				.FirstOrDefaultAsync(cancellationToken: cancellationToken);

			if(informalEdoRequest is null)
			{
				_logger.LogWarning(
					"Не найдена заявка на ЭДО для не формализованного документа {InformalDocumentId} задачи {EdoTaskId}",
					orderDocumentId,
					document.InformalDocumentTaskId);
				
				return;
			}

			var edoTask = informalEdoRequest.Task;

			if(edoTask is null)
			{
				_logger.LogWarning(
					"Задача ЭДО {EdoTaskId} не найдена",
					document.InformalDocumentTaskId);
				return;
			}

			if(informalEdoRequest.IsBill)
			{
				var snapshot = JsonSerializer.Deserialize<InfoForCreatingEdoInformalOrderDocument>(
					informalEdoRequest.DocumentSnapshot);

				if(snapshot?.FileData != null && snapshot.FileData.Image == null)
				{
					snapshot.FileData.Image = orderDocumentFileData.Image;
				}

				if(snapshot?.IsBill != true || snapshot.FileData?.Image == null || snapshot.FileData.Image.Length == 0)
				{
					throw new InvalidOperationException($"У заявки счета №{informalEdoRequest.Id} отсутствует PDF снимка");
				}

				await ResolveEdoTypeAsync(
					document,
					snapshot.CounterpartyInfoForEdo?.Inn,
					snapshot.CounterpartyInfoForEdo?.TaxcomEdoAccountId,
					cancellationToken);

				if(document.EdoType == EdoType.Diadoc)
				{
					await _publishEndpoint.Publish(
						new DiadocDocflowInformalDocumentSendEvent
						{
							ToBoxId = snapshot.CounterpartyInfoForEdo?.TaxcomEdoAccountId,
							CounterpartyInn = snapshot.CounterpartyInfoForEdo?.Inn,
							EdoOutgoingDocumentId = document.Id,
							EdoTaskId = edoTask.Id,
							FileName = snapshot.FileData.FileName,
							Content = snapshot.FileData.Image,
							IsBill = true
						},
						cancellationToken);
				}
				else
				{
					await _publishEndpoint.Publish(
						new TaxcomDocflowInformalDocumentSendEvent
						{
							EdoAccount = snapshot.OrganizationInfoForEdo.TaxcomEdoAccountId,
							EdoOutgoingDocumentId = document.Id,
							DocumentInfo = snapshot,
							EdoTaskId = edoTask.Id
						},
						cancellationToken);
				}
				// Данные не менялись, Commit сохраняет сообщение в outbox
				await _uow.CommitAsync(cancellationToken);
				
				return;
			}

			var order = await _uow.Session.GetAsync<OrderEntity>(orderDocumentFileData.OrderId, cancellationToken);
			if(order is null)
			{
				_logger.LogWarning("Заказ №{OrderId} не найден", orderDocumentFileData.OrderId);
				return;
			}

			var sender = order.Contract.Organization;
			var counterpartyEdoAccount = await _uow.Session.Query<CounterpartyEdoAccountEntity>()
				.Where(x => x.Counterparty.INN == order.Client.INN
					&& x.OrganizationId == order.Contract.Organization.Id
					&& x.IsDefault)
				.FirstOrDefaultAsync(cancellationToken);

			await ResolveEdoTypeAsync(
				document,
				order.Client.INN,
				counterpartyEdoAccount?.PersonalAccountIdInEdo,
				cancellationToken);

			if(sender.TaxcomEdoSettings is null && document.EdoType != EdoType.Diadoc)
			{
				_logger.LogWarning("Настройки ЭДО Такском не найдены для организации отправителя {SenderId}", sender.Id);
				return;
			}

			try
			{
				var informalDocument = order.OrderDocuments
					.FirstOrDefault(x => x.Type == informalEdoRequest.OrderDocumentType);

				if(informalDocument is null)
				{
					_logger.LogWarning(
						"Документ заказа {OrderDocumentType} для заказа {OrderId} не найден",
						informalEdoRequest.OrderDocumentType,
						order.Id);

					return;
				}

				var handler = _documentHandlerFactory.GetHandler(informalDocument.Type);
				var documentInfo = await handler.ProcessDocument(order, orderDocumentFileData, informalDocument.Id, cancellationToken);

				await ResolveEdoTypeAsync(
					document,
					documentInfo.CounterpartyInfoForEdo?.Inn ?? order.Client.INN,
					documentInfo.CounterpartyInfoForEdo?.TaxcomEdoAccountId,
					cancellationToken);

				if(document.EdoType == EdoType.Diadoc)
				{
					await _publishEndpoint.Publish(
						new DiadocDocflowInformalDocumentSendEvent
						{
							ToBoxId = documentInfo.CounterpartyInfoForEdo?.TaxcomEdoAccountId,
							CounterpartyInn = documentInfo.CounterpartyInfoForEdo?.Inn,
							EdoOutgoingDocumentId = document.Id,
							EdoTaskId = informalEdoRequest.Task.Id,
							FileName = documentInfo.FileData?.FileName,
							Content = documentInfo.FileData?.Image,
							IsBill = documentInfo.IsBill
						},
						cancellationToken);
				}
				else
				{
					var message = new TaxcomDocflowInformalDocumentSendEvent
					{
						EdoAccount = sender.TaxcomEdoSettings.EdoAccount,
						EdoOutgoingDocumentId = document.Id,
						DocumentInfo = documentInfo,
						EdoTaskId = informalEdoRequest.Task.Id
					};

					await _publishEndpoint.Publish(message, cancellationToken);
				}
				// Данные не менялись, Commit сохраняет сообщение в outbox
				await _uow.CommitAsync(cancellationToken);

				_logger.LogInformation("Отправка не формализованного документа заказа №{InformalDocumentId}", orderDocumentId);
			}
			catch(NotSupportedException ex)
			{
				_logger.LogWarning(ex, "Неподдерживаемый тип документа: {OrderDocumentType}", informalEdoRequest.OrderDocumentType);
			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Ошибка при отправке не формализованного документа заказа №{InformalDocumentId}",
					orderDocumentId);

				throw;
			}
		}

		private async Task ResolveEdoTypeAsync(
			OutgoingEdoDocument document,
			string customerInn,
			string customerEdoAccountId,
			CancellationToken cancellationToken)
		{
			if(document is null || string.IsNullOrWhiteSpace(customerInn) || string.IsNullOrWhiteSpace(customerEdoAccountId))
			{
				return;
			}

			var counterpartyEdoAccount = await _uow.Session.Query<CounterpartyEdoAccountEntity>()
				.Where(x => x.Counterparty.INN == customerInn
					&& x.PersonalAccountIdInEdo == customerEdoAccountId)
				.FirstOrDefaultAsync(cancellationToken);

			if(counterpartyEdoAccount is null)
			{
				return;
			}

			// TODO: костыль для тестового стенда. Определять провайдера по коду оператора "2BM" нельзя,
			// нужно добавить enum типа/провайдера кабинета клиента (например, EdoType) в CounterpartyEdoAccountEntity
			// и использовать его вместо сравнения с кодом оператора. Пока оставлено для теста.
			var edoType = string.Equals(
				counterpartyEdoAccount.EdoOperator?.Code,
				"2BM",
				StringComparison.OrdinalIgnoreCase)
				? EdoType.Diadoc
				: EdoType.Taxcom;

			if(document.EdoType != edoType)
			{
				document.EdoType = edoType;
				await _uow.SaveAsync(document, cancellationToken: cancellationToken);
			}
		}

		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
