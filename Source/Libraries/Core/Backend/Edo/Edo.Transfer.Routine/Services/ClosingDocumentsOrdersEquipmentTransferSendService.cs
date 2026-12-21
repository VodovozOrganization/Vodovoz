using Edo.Contracts.Messages.Events;
using Edo.Transfer.Routine.Options;
using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TransactionalOutbox.MassTransit;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Delivery;
using Vodovoz.Settings.Organizations;

namespace Edo.Transfer.Routine.Services
{
	public class ClosingDocumentsOrdersEquipmentTransferSendService
	{
		private readonly ILogger<ClosingDocumentsOrdersEquipmentTransferSendService> _logger;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IOrganizationSettings _organizationSettings;
		private readonly IDeliveryScheduleSettings _deliveryScheduleSettings;
		private readonly IOptionsMonitor<ClosingDocumentsOrdersUpdSendSettings> _optionsMonitor;
		private readonly IOrderRepository _orderRepository;
		private readonly IUnitOfWorkOutbox<IBus> _outbox;

		private readonly IEnumerable<OrderStatus> _orderStatusesToSendUpd =
			new[]
			{
				OrderStatus.Shipped,
				OrderStatus.Closed,
				OrderStatus.UnloadingOnStock
			};

		public ClosingDocumentsOrdersEquipmentTransferSendService(
			ILogger<ClosingDocumentsOrdersEquipmentTransferSendService> logger,
			IUnitOfWorkFactory unitOfWorkFactory,
			IOrganizationSettings organizationSettings,
			IDeliveryScheduleSettings deliveryScheduleSettings,
			IOptionsMonitor<ClosingDocumentsOrdersUpdSendSettings> optionsMonitor,
			IOrderRepository orderRepository,
			IUnitOfWorkOutbox<IBus> outbox
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_organizationSettings = organizationSettings ?? throw new ArgumentNullException(nameof(organizationSettings));
			_deliveryScheduleSettings = deliveryScheduleSettings ?? throw new ArgumentNullException(nameof(deliveryScheduleSettings));
			_optionsMonitor = optionsMonitor;
			_orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
			_outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
		}

		public async Task Send(CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(nameof(ClosingDocumentsOrdersUpdSendService)))
			{
				var orders = await GetEquipmentTransferOrdersToSendEdoRequest(uow, cancellationToken);
				var edoRequests = await CreateEquipmentTransferEdoRequests(uow, orders, cancellationToken);

				await PublishEdoRequestCreatedEvents(uow, edoRequests, cancellationToken);

				await uow.CommitAsync(cancellationToken);
			}
		}


		private async Task<IEnumerable<OrderEntity>> GetEquipmentTransferOrdersToSendEdoRequest(IUnitOfWork uow, CancellationToken cancellationToken)
		{
			_logger.LogInformation("Получаем заказы для отправки ЭДО акта приёма-передачи оборудования");

			var orders = await _orderRepository.GetOrdersForEquipmentTransferEdoAsync(
				uow,
				_optionsMonitor.CurrentValue.MaxDaysFromDeliveryDate,
				_deliveryScheduleSettings.ClosingDocumentDeliveryScheduleId,
				_orderStatusesToSendUpd,
				cancellationToken);

			_logger.LogInformation(
				"Найдено {OrdersCount} заказов для отправки ЭДО акта приёма-передачи оборудования",
				orders.Count());

			return orders;
		}

		private async Task<IEnumerable<OrderDocumentInformalEdoRequest>> CreateEquipmentTransferEdoRequests(
			IUnitOfWork uow, IEnumerable<OrderEntity> orders, CancellationToken cancellationToken)
		{
			_logger.LogInformation("Создаем заявки на ЭДО акта приёма-передачи оборудования");

			var edoRequests = new List<OrderDocumentInformalEdoRequest>();

			foreach(var order in orders)
			{
				if(order is null)
				{
					continue;
				}

				var orderDocument = order.OrderDocuments
					.FirstOrDefault(doc => doc.Type == OrderDocumentType.EquipmentTransfer && doc.Order.Id == order.Id);

				if(orderDocument == null)
				{
					_logger.LogWarning(
						"Документ типа {DocumentType} для заказа №{OrderId} не найден.",
						OrderDocumentType.EquipmentTransfer,
						order.Id);
					continue;
				}

				var edoRequest = CreateEquipmentTransferEdoRequest(order, orderDocument);

				await uow.SaveAsync(edoRequest, cancellationToken: cancellationToken);

				edoRequests.Add(edoRequest);
			}

			_logger.LogInformation("Создано {EdoRequestsCount} заявок", edoRequests.Count);

			return edoRequests;
		}


		private OrderDocumentInformalEdoRequest CreateEquipmentTransferEdoRequest(OrderEntity order, OrderDocumentEntity orderDocument)
		{
			var edoRequest = new OrderDocumentInformalEdoRequest
			{
				Time = DateTime.Now,
				Source = EdoRequestSource.Manual,
				Order = order,
				OrderDocument = orderDocument,
				LegacyOrderDocumentType = OrderDocumentType.EquipmentTransfer,
				LegacySourceDocumentId = orderDocument.Id
			};

			return edoRequest;
		}

		private async Task PublishEdoRequestCreatedEvents(
			IUnitOfWork uow,
			IEnumerable<EdoRequest> edoRequests,
			CancellationToken cancellationToken)
		{
			if(edoRequests is null || !edoRequests.Any())
			{
				_logger.LogInformation("Нет новых заявок по ЭДО для отправки событий");

				return;
			}

			foreach(var edoRequest in edoRequests)
			{
				_logger.LogInformation("Сохраняем в outbox событие о создании заявки по ЭДО. RequestId: {RequestId}.", edoRequest.Id);

				await _outbox.GetPublishEndpoint(uow).Publish(
					new InformalEdoRequestCreatedEvent { InformalRequestId = edoRequest.Id },
					cancellationToken);
			}
		}
	}
}
