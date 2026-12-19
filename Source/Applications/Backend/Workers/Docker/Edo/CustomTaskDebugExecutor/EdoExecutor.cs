using Core.Infrastructure;
using Edo.Admin;
using Edo.CodesSaver;
using Edo.Contracts.Messages.Events;
using Edo.Docflow;
using Edo.Documents;
using Edo.InformalOrderDocuments.Handlers;
using Edo.Receipt.Dispatcher;
using Edo.Receipt.Sender;
using Edo.Scheduler.Service;
using Edo.Tender;
using Edo.Transfer.Dispatcher;
using Edo.Transfer.Sender;
using Edo.Withdrawal;
using EdoService.Library.Services;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MoreLinq.Extensions;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Taxcom.Docflow.Utility;
using TaxcomEdo.Client;
using TaxcomEdo.Contracts.Documents;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Organizations;

namespace CustomTaskDebugExecutor
{
	public class EdoExecutor
	{
		private readonly IServiceProvider _serviceProvider;
		private readonly IEdoRepository _edoRepository;

		public EdoExecutor(
			IServiceProvider serviceProvider,
			IEdoRepository edoRepository)
		{
			_serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
		}

		public async Task TrySendEdoEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine();
			Console.WriteLine("Утилита ручного запуска ЭДО этапов:");
			Console.WriteLine();

			Console.WriteLine("1. EdoRequestCreatedEvent - [Edo.Scheduler]");
			Console.WriteLine("   Выбор типа задачи и создание задачи по заявке");
			Console.WriteLine();

			Console.WriteLine("2. DocumentTaskCreatedEvent - [Edo.Document]");
			Console.WriteLine("   Первичная подготовка данных в задаче на отправку ЭДО документа клиенту");
			Console.WriteLine();

			Console.WriteLine("3. TransferCompleteEvent (для ЭДО документов) - [Edo.Document]");
			Console.WriteLine("   Продолжение обработки после трансфера задачи на отправку ЭДО документа клиенту");
			Console.WriteLine();

			Console.WriteLine("4. OrderDocumentAcceptedEvent - [Edo.Document]");
			Console.WriteLine("   Завершение, после приема клиентом документов, задачи на отправку ЭДО документа клиенту");
			Console.WriteLine();

			Console.WriteLine("5. ReceiptTaskCreatedEvent - [Edo.Receipt.Dispatcher]");
			Console.WriteLine("   Первичная подготовка данных в задаче на отправку чека клиенту");
			Console.WriteLine();

			Console.WriteLine("6. TransferCompleteEvent (для чеков) - [Edo.Receipt.Dispatcher]");
			Console.WriteLine("   Продолжение обработки после трансфера задачи на отправку чека клиенту");
			Console.WriteLine();

			Console.WriteLine("7. ReceiptReadyToSendEvent - [Edo.Receipt.Sender]");
			Console.WriteLine("   Отправка в кассу подготовленных чеков по задаче на отправку чека клиенту");
			Console.WriteLine();

			Console.WriteLine("8. SaveCodesTaskCreatedEvent - [Edo.CodesSaver]");
			Console.WriteLine("   Сохранение кодов приложенных к задаче на сохранение кодов");
			Console.WriteLine();

			Console.WriteLine("9. TransferDocumentSendEvent - [Edo.Docflow]");
			Console.WriteLine("   Подготовка Dto УПД для клиента и отправка ЭДО провайдеру");
			Console.WriteLine();

			Console.WriteLine("10.OrderDocumentSendEvent - [Edo.Docflow]");
			Console.WriteLine("   Подготовка Dto УПД для трансфера и отправка ЭДО провайдеру");
			Console.WriteLine();

			Console.WriteLine("11.TransferRequestCreatedEvent - [Edo.Transfer.Dispatcher]");
			Console.WriteLine("   Распределение заявок на трансфер по направлениям в трансфер задачи");
			Console.WriteLine();

			Console.WriteLine("12.TransferDocumentAcceptedEvent - [Edo.Transfer.Dispatcher]");
			Console.WriteLine("   Перепроверка всех заявок по связанным трансферам после приема задачи на трансфер");
			Console.WriteLine();

			Console.WriteLine("13.TransferTaskReadyToSendEvent - [Edo.Transfer.Sender]");
			Console.WriteLine("   Создание трансфер заказа и трансфер документа");
			Console.WriteLine();

			Console.WriteLine("14.Отправка трансфера (так же как в SendStaleTasks в Edo.Transfer.Routine) - [Edo.Transfer.Dipatcher]");
			Console.WriteLine();

			Console.WriteLine("15.Отправить ивенты (нужно написать сначала запрос)");
			Console.WriteLine();

			Console.WriteLine("16.Переобработка подписаний документов Taxcom");
			Console.WriteLine();
			
			Console.WriteLine("17. TenderTaskCreatedEvent");
			Console.WriteLine("Первичная подготовка данных в задаче на отправку документа по Тендеру");
		
			Console.WriteLine("18. TransferSendPreparer");
			Console.WriteLine("TransferSendPreparer");
			
			Console.WriteLine("19. TransferCompleteEvent (для Тендера) - [Edo.Tender]");
			Console.WriteLine("   Продолжение обработки после трансфера задачи на отправку Тендера клиенту");
			Console.WriteLine();
			
			Console.WriteLine("20. WithdrawalTaskCreatedEvent (для Вывода из оборота) - [Edo.Withdrawal]");
			Console.WriteLine("    Первичная подготовка данных в задаче на отправку документа вывода из оборота");
			Console.WriteLine();

			Console.WriteLine("21. InformalEdoRequestCreatedEvent (создание задачи на отправку неформализованного документа заказа) - [Edo.InformalOrderDocuments]");
			Console.WriteLine("    Первичная подготовка данных в задаче на отправку");
			Console.WriteLine();

			Console.WriteLine("22. InformalOrderDocumenTaskCreatedEvent (отправка неформализованного документа заказа) - [Edo.InformalOrderDocuments]");
			Console.WriteLine("    Событие создания задачи на отправку ЭДО неформализованного документа клиенту");
			Console.WriteLine();
			
			Console.WriteLine("23. SendInformalOrderDocument (отправка неформализованного документа заказа)");
			Console.WriteLine("    Событие отправки ЭДО неформализованного документа клиенту. Функционал работает пока только для счетов!!!");
			Console.WriteLine();
			
			Console.WriteLine("24. Обновить статус ДО");
			Console.WriteLine();

			Console.WriteLine("25. OrderDocflowCompletedEvent (отправка события о том, что документооборот УПД по заказу успешно завершён) - [Edo.Documents]");
			Console.WriteLine("    Событие для создания заявки на вывод из оборота кодов в ЧЗ");
			Console.WriteLine();

			Console.WriteLine("26. WithdrawalEdoRequestCreatedEvent (отправка события о том, что создана заявка на вывод кодов из оборота) - [Edo.Scheduler]");
			Console.WriteLine("    Событие для создания задачи на вывод из оборота кодов в ЧЗ");
			Console.WriteLine();

			Console.WriteLine("27. OrderDocumentCancelledEvent (отправка события отмены клиентского документа ЭДО)");
			Console.WriteLine("    Событие для отмены таски по клиентскому документу ЭДО и отвязки кодов");
			Console.WriteLine();

			Console.Write("Выберите действие: ");
			var messageNumber = int.Parse(Console.ReadLine());

			switch(messageNumber)
			{
				case 1:
					await ReceiveEdoRequestCreatedEvent(cancellationToken);
					break;
				case 2:
					await ReceiveDocumentTaskCreatedEvent(cancellationToken);
					break;
				case 3:
					await ReceiveDocumentTransferCompleteEvent(cancellationToken);
					break;
				case 4:
					await ReceiveOrderDocumentAcceptedEvent(cancellationToken);
					break;
				case 5:
					await ReceiveReceiptTaskCreatedEvent(cancellationToken);
					break;
				case 6:
					await ReceiveReceiptTransferCompleteEvent(cancellationToken);
					break;
				case 7:
					await ReceiveReceiptReadyToSendEvent(cancellationToken);
					break;
				case 8:
					await ReceiveSaveCodesTaskCreatedEvent(cancellationToken);
					break;
				case 9:
					await ReceiveTransferDocumentSendEvent(cancellationToken);
					break;
				case 10:
					await ReceiveOrderDocumentSendEvent(cancellationToken);
					break;
				case 11:
					await ReceiveTransferRequestCreatedEvent(cancellationToken);
					break;
				case 12:
					await ReceiveTransferDocumentAcceptedEvent(cancellationToken);
					break;
				case 13:
					await ReceiveTransferTaskReadyToSendEvent(cancellationToken);
					break;
				case 14:
					await SendTransferTask(cancellationToken);
					break;
				case 15:
					await SendEvents(cancellationToken);
					break;
				case 16:
					await RehandleTaxcomAcceptDocuments(cancellationToken);
					break;
				case 17:
					await ReceiveTenderTaskCreatedEvent(cancellationToken);
					break;
				case 18:
					await ReceiveTransferTaskPrepareToSendEvent(cancellationToken);
					break;
				case 19:
					await ReceiveTenderTransferCompleteEvent(cancellationToken);
					break;
				case 20:
					await ReceiveWithdrawalCreateEvent(cancellationToken);
					break;
				case 21:
					await ReceiveInformalEdoRequestCreatedEvent(cancellationToken);
					break;
				case 22:
					await ReceiveInformalDocumentTaskCreatedEvent(cancellationToken);
					break;
				case 23:
					await SendInformalOrderDocument(cancellationToken);
					break;
				case 24:
					await UpdateDocflowStatus();
					break;
				case 25:
					await ReceiveOrderDocflowCompletedEvent(cancellationToken);
					break;
				case 26:
					await ReceiveWithdrawalEdoRequestCreatedEvent(cancellationToken);
					break;
				case 27:
					await ReceiveOrderDocumentCancelledEvent(cancellationToken);
					break;
				default:
					break;
			}
		}

		private async Task ReceiveTransferTaskPrepareToSendEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Transfer");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}
			
			var service = _serviceProvider.GetRequiredService<TransferSendPreparer>();
			await service.PrepareSendAsync(id, cancellationToken);
		}

		private async Task ReceiveTenderTaskCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Tender (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<TenderEdoTaskHandler>();
			await service.HandleNew(id, cancellationToken);
		}

		private async Task ReceiveEdoRequestCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id клиентской ЭДО заявки (edo_customer_requests)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<EdoTaskScheduler>();
			await service.CreateTask(id, cancellationToken);
		}

		private async Task ReceiveInformalEdoRequestCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО заявки (informal_edo_requests)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<EdoTaskScheduler>();
			await service.CreateOrderDocumentTask(id, cancellationToken);
		}

		private async Task ReceiveDocumentTaskCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Document (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<DocumentEdoTaskHandler>();
			await service.HandleNew(id, cancellationToken);
		}

		private async Task ReceiveInformalDocumentTaskCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом InformalOrderDocument (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<OrderDocumentEdoTaskHandler>();
			await service.HandleNew(id, cancellationToken);
		}

		private async Task ReceiveDocumentTransferCompleteEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Завершение трансфера для документов (не чеков)");
			Console.WriteLine("Необходимо ввести Id итерации трансфера (edo_transfer_request_iterations)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<DocumentEdoTaskHandler>();
			await service.HandleTransfered(id, cancellationToken);
		}
		
		private async Task ReceiveTenderTransferCompleteEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Завершение трансфера для Тендера");
			Console.WriteLine("Необходимо ввести Id итерации трансфера (edo_transfer_request_iterations)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<TenderEdoTaskHandler>();
			await service.HandleTransfered(id, cancellationToken);
		}

		private async Task ReceiveOrderDocumentAcceptedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО документа с типом Order (edo_outgoing_documents)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<DocumentEdoTaskHandler>();
			await service.HandleAccepted(id, cancellationToken);
		}

		private async Task ReceiveReceiptTaskCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Receipt (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<ReceiptEdoTaskHandler>();
			await service.HandleNew(id, cancellationToken);
		}

		private async Task ReceiveReceiptTransferCompleteEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Завершение трансфера для чеков");
			Console.WriteLine("Необходимо ввести Id итерации трансфера (edo_transfer_request_iterations)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			try
			{
				var service = _serviceProvider.GetRequiredService<ReceiptEdoTaskHandler>();
				await service.HandleTransfered(id, cancellationToken);
				Console.WriteLine("Завершение трансфера для чеков выполнено успешно");
				Console.ReadLine();
			}
			catch(Exception e)
			{
				Console.WriteLine($"Ошибка при завершении трансфера для чеков: {e.Message}");
				Console.ReadLine();
			}
		}

		private async Task ReceiveReceiptReadyToSendEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Receipt (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<ReceiptSender>();
			await service.HandleReceiptSendEvent(id, cancellationToken);
		}

		private async Task ReceiveSaveCodesTaskCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом SaveCodes (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<SaveCodesEventHandler>();
			await service.Handle(id, cancellationToken);
		}

		private async Task ReceiveTransferDocumentSendEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО документа с типом Transfer (edo_outgoing_documents)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<DocflowSendHandler>();
			await service.SendTransferDocument(id, cancellationToken);
		}

		private async Task ReceiveOrderDocumentSendEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО документа с типом Order (edo_outgoing_documents)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<DocflowSendHandler>();
			await service.SendOrderDocument(id, cancellationToken);
		}

		private async Task ReceiveTransferRequestCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id итерации трансфера (edo_transfer_request_iterations)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<TransferEdoHandler>();
			await service.HandleNewTransfer(id, cancellationToken);
		}

		private async Task ReceiveTransferDocumentAcceptedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО документа с типом Transfer (edo_outgoing_documents)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<TransferEdoHandler>();
			await service.HandleTransferDocumentAcceptance(id, cancellationToken);
		}

		private async Task ReceiveTransferTaskReadyToSendEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Transfer (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<TransferSender>();
			await service.HandleReadyToSend(id, cancellationToken);
		}

		private async Task SendTransferTask(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Transfer (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<TransferEdoHandler>();
			await service.MoveToPrepareToSend(id, cancellationToken);
		}
		
		private static async Task<IEnumerable<string>> WithNotAcceptedBuyerTitle(
			ITaxcomApiClient taxcomApiClient,
			Guid docflowId,
			IEnumerable<string> transactionCodes)
		{
			var codes = transactionCodes ?? Enumerable.Empty<string>();
			if(!TaxcomDocflowStateByTransactions.ContainsBuyerTitle(codes))
			{
				return codes;
			}

			try
			{
				var raw = await taxcomApiClient.GetDocFlowRawData(docflowId.ToString());
				if(raw.IsFailure || raw.Value == null)
				{
					return codes;
				}

				return TaxcomDocflowStateByTransactions.WithBuyerTitleResult(
					codes,
					BuyerTitleAcceptance.ReadResultCode(raw.Value));
			}
			catch(Exception)
			{
				return codes;
			}
		}
		
		private async Task SendInformalOrderDocument(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи не формализованного документа (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var taskId = int.Parse(Console.ReadLine());

			if(taskId <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}
			
			using var uow = _serviceProvider.GetRequiredService<IUnitOfWorkFactory>().CreateWithoutRoot();
			
			var task = await uow.Session.GetAsync<EdoTask>(taskId, cancellationToken);

			if(task is null)
			{
				throw new InvalidOperationException($"Не найдена задача №{taskId}");
			}
			
			var informalEdoRequest = uow
				.GetAll<InformalEdoRequest>()
				.FirstOrDefault(x => x.Task.Id == task.Id);

			if(informalEdoRequest is null)
			{
				throw new InvalidOperationException($"Не найдена заявка под номер задачи {taskId}");
			}
			
			if(informalEdoRequest.IsBill)
			{
				var snapshot = JsonSerializer.Deserialize<InfoForCreatingEdoInformalOrderDocument>(
					informalEdoRequest.DocumentSnapshot);
				if(snapshot?.IsBill != true || snapshot.FileData == null)
				{
					throw new InvalidOperationException($"У заявки счета №{informalEdoRequest.Id} отсутствует PDF снимка");
				}

				var billFileStorageService = _serviceProvider.GetRequiredService<IBillEdoDocumentFileStorageService>();
				var docflowSendHandler = _serviceProvider.GetRequiredService<DocflowSendHandler>();

				if(snapshot.FileData.Image == null)
				{
					snapshot.FileData.Image = await billFileStorageService.GetAsync(snapshot.MainDocumentId, cancellationToken);
				}
				
				if(snapshot.FileData.Image.Length == 0)
				{
					throw new InvalidOperationException($"PDF счета заявки №{informalEdoRequest.Id} пустой");
				}
				
				var document = uow
					.GetAll<OutgoingInformalEdoDocument>()
					.FirstOrDefault(x => x.InformalDocumentTaskId == task.Id);
				
				if(document is null)
				{
					throw new InvalidOperationException($"Не найден документ привязанный к таске {taskId}");
				}
				
				await docflowSendHandler.SendInformalOrderDocument(document.Id, snapshot.FileData, cancellationToken);
			}
		}

		private async Task UpdateDocflowStatus()
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id документооборота, статус которого надо обновить");
			Console.Write("Введите Id (0 - выход): ");
			var docflowId = Console.ReadLine();
			
			if(string.IsNullOrWhiteSpace(docflowId))
			{
				Console.WriteLine("Выход");
				return;
			}
			
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id организации, от которой шла отправка");
			Console.Write("Введите Id (0 - выход): ");
			var organizationId = int.Parse(Console.ReadLine());
			
			if(organizationId <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			try
			{
				var taxcomApiClient = _serviceProvider.GetRequiredService<ITaxcomApiClient>();
				var uowFactory = _serviceProvider.GetRequiredService<IUnitOfWorkFactory>();

				using var uow = uowFactory.CreateWithoutRoot();
				var org = uow.GetById<OrganizationEntity>(organizationId) 
					?? throw new InvalidOperationException("Не найдена организация, по которой был отправлен документ");

				var edoAccount = org.TaxcomEdoSettings.EdoAccount;
				var description = await taxcomApiClient.GetDocflowStatus(docflowId, edoAccount);
				var mainDocument = description.DocFlow.Documents.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.Definition.Identifiers.ExternalIdentifier)) 
					?? throw new InvalidOperationException("Не найден главный документ");

				EdoDocFlowStatus? reportedStatus = null;
				if(Enum.TryParse(description.DocFlow.Status, true, out EdoDocFlowStatus parsedStatus))
				{
					reportedStatus = parsedStatus;
				}

				var transactionCodes = await WithNotAcceptedBuyerTitle(
					taxcomApiClient,
					description.DocFlow.Id,
					description.DocFlow.Documents?.Select(document => document.TransactionCode));

				var state = TaxcomDocflowStateByTransactions.Resolve(
					reportedStatus,
					transactionCodes);
				var docflowUpdatedEvent = new OutgoingTaxcomDocflowUpdatedEvent
				{
					DocFlowId = description.DocFlow.Id,
					EdoAccount = edoAccount,
					MainDocumentId = mainDocument.Definition.Identifiers.ExternalIdentifier,
					Status = state.Status?.ToString() ?? description.DocFlow.Status,
					StatusChangeDateTime = description.DocFlow.StatusChangeDateTime,
					IsReceived = state.IsReceived
				};
				
				// Ручная отправка события без транзакции: напрямую в шину, мимо outbox
				var bus = _serviceProvider.GetRequiredService<IBus>();
				await bus.Publish(docflowUpdatedEvent);
			}
			catch(Exception ex)
			{
				Console.WriteLine("Произошла ошибка при попытке обновления статуса ДО");
				Console.WriteLine(ex.Message);
			}
		}

		private async Task SendEvents(CancellationToken cancellationToken)
		{
			throw new NotImplementedException("Перепроверь запрос");

			/*using var uow = _serviceProvider.GetRequiredService<IUnitOfWork>();
			var ids = await uow.Session.CreateSQLQuery(
				@"
				select 
					ecr.id
				from edo_customer_requests ecr
				where ecr.order_task_id is null
				and ecr.source != 'Manual'
				;
				").ListAsync<uint>(cancellationToken);

			var bus = _serviceProvider.GetRequiredService<IBus>();
			var events = ids.Select(x => bus.Publish(new EdoRequestCreatedEvent { Id = (int)x }, cancellationToken));
			await Task.WhenAll(events);*/
		}

		private async Task ReceiveWithdrawalCreateEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id задачи с типом Withdrawal (edo_tasks)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<WithdrawalTaskCreatedHandler>();
			await service.HandleWithdrawal(id, cancellationToken);
		}

		private async Task ReceiveOrderDocflowCompletedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО документа с типом Order (edo_outgoing_documents)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<WithdrawalEdoRequestHandler>();
			await service.HandleOrderDocflowCompleted(id, cancellationToken);
		}

		private async Task ReceiveWithdrawalEdoRequestCreatedEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id заявки на вывод из оборота (edo_customer_requests типа Withdrawal)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<EdoTaskScheduler>();
			await service.CreateTask(id, cancellationToken);
		}

		private async Task RehandleTaxcomAcceptDocuments(CancellationToken cancellationToken)
		{
			throw new NotImplementedException("Перепроверь время");
			Console.WriteLine();
			Console.WriteLine("1. ВВ:");
			Console.WriteLine("2. МБН:");
			Console.WriteLine("3. МН:");
			Console.WriteLine("4. ЮГ:");
			Console.WriteLine("5. СЕВЕР:");
			Console.WriteLine();
			Console.WriteLine("Необходимо выбрать организацию:");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var organizationsSettings = _serviceProvider.GetRequiredService<IOptions<TaxcomOrganizationsSettings>>().Value;
			TaxcomSettings selectedOrganization = null;
			switch(id)
			{
				case 1:
					selectedOrganization = organizationsSettings.VV;
					break;
				case 2:
					selectedOrganization = organizationsSettings.MBN;
					break;
				case 3:
					selectedOrganization = organizationsSettings.MN;
					break;
				case 4:
					selectedOrganization = organizationsSettings.South;
					break;
				case 5:
					selectedOrganization = organizationsSettings.North;
					break;
				default:
					break;
			}
			var from = DateTime.Parse("2025-03-17 11:41:47.000");
			var to = DateTime.Parse("2025-04-14 16:18:10.000");
			var service = _serviceProvider.GetRequiredService<DocflowStatusesService>();
			try
			{
				await service.RehandleDocflowStatuses(selectedOrganization, from, to, cancellationToken);
			}
			catch(Exception ex)
			{
				throw;
			}
		}

		private async Task ReceiveOrderDocumentCancelledEvent(CancellationToken cancellationToken)
		{
			Console.WriteLine();
			Console.WriteLine("Необходимо ввести Id ЭДО документа с типом Order (edo_outgoing_documents)");
			Console.Write("Введите Id (0 - выход): ");

			var id = int.Parse(Console.ReadLine());

			if(id <= 0)
			{
				Console.WriteLine("Выход");
				return;
			}

			var service = _serviceProvider.GetRequiredService<EdoCancellationService>();
			await service.AcceptOrderTaskCancellation(id, cancellationToken);
		}
	}
}
