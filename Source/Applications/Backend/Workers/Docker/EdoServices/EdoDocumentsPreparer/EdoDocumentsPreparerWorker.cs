using EdoService.Library.Factories;
using EdoService.Library.Services;
using MassTransit;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TaxcomEdo.Library.Options;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.Documents;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.Settings.Delivery;
using Vodovoz.Zabbix.Sender;

namespace EdoDocumentsPreparer
{
	/// <summary>
	/// Создает заявки на отправку счетов по ЭДО для заказов, сохраненных в обход диалога заказа.
	/// </summary>
	public class EdoDocumentsPreparerWorker : BackgroundService
	{
		private static readonly IEnumerable<OrderDocumentType> _orderDocumentTypesForSendBill
			= new[] { OrderDocumentType.Bill, OrderDocumentType.SpecialBill };

		private readonly ILogger<EdoDocumentsPreparerWorker> _logger;
		private readonly IZabbixSender _zabbixSender;
		private readonly DocumentFlowOptions _documentFlowOptions;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IOrderRepository _orderRepository;
		private readonly IDeliveryScheduleSettings _deliveryScheduleSettings;
		private readonly IBillEdoRequestSender _billEdoRequestSender;
		private readonly IHostApplicationLifetime _applicationLifetime;
		private readonly DateTime _startDate;

		public EdoDocumentsPreparerWorker(
			ILogger<EdoDocumentsPreparerWorker> logger,
			IZabbixSender zabbixSender,
			IOptions<DocumentFlowOptions> documentFlowOptions,
			IUnitOfWorkFactory unitOfWorkFactory,
			IOrderRepository orderRepository,
			IDeliveryScheduleSettings deliveryScheduleSettings,
			IBillEdoRequestSender billEdoRequestSender,
			IHostApplicationLifetime applicationLifetime)
		{
			_logger = logger;
			_zabbixSender = zabbixSender ?? throw new ArgumentNullException(nameof(zabbixSender));
			_documentFlowOptions = (documentFlowOptions ?? throw new ArgumentNullException(nameof(documentFlowOptions))).Value;
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
			_deliveryScheduleSettings = deliveryScheduleSettings ?? throw new ArgumentNullException(nameof(deliveryScheduleSettings));
			_billEdoRequestSender = billEdoRequestSender ?? throw new ArgumentNullException(nameof(billEdoRequestSender));
			_applicationLifetime = applicationLifetime ?? throw new ArgumentNullException(nameof(applicationLifetime));
			_startDate = DateTime.Now;
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while(!stoppingToken.IsCancellationRequested)
			{
				_logger.LogInformation("Worker running at: {time}", DateTimeOffset.Now);

				try
				{
					if((DateTime.Now - _startDate).TotalDays > 0.2)
					{
						_logger.LogInformation("EdoDocumentsPreparerWorker termination to prevent memory leak at: {time}", DateTimeOffset.Now);
						_applicationLifetime.StopApplication();
						return;
					}

					await Task.Delay(1000 * _documentFlowOptions.DelayBetweenPreparingInSeconds, stoppingToken);

					using var uow = _unitOfWorkFactory.CreateWithoutRoot();

					await PrepareBillsForSend(uow, stoppingToken);
					await PreparePendingBillsForSend(uow, stoppingToken);

					await _zabbixSender.SendIsHealthyAsync(nameof(EdoDocumentsPreparerWorker), stoppingToken);
				}
				catch(Exception e)
				{
					_logger.LogError(e, "Ошибка при запуске подготовки заявок счетов для отправки");
				}
			}
		}

		private async Task PrepareBillsForSend(IUnitOfWork uow, CancellationToken cancellationToken)
		{
			var startDate = DateTime.Today.AddDays(_documentFlowOptions.AddDaysForBillsPreparing);
			var orderIds = _orderRepository.GetOrdersForEdoSendBills(
					uow, startDate, _deliveryScheduleSettings.ClosingDocumentDeliveryScheduleId)
				.Select(x => x.Id).ToList();

			foreach(var orderId in orderIds)
			{
				using var orderUow = _unitOfWorkFactory.CreateWithoutRoot("Подготовка заявки счета заказа для ЭДО");
				try
				{
					var order = orderUow.GetById<Order>(orderId);
					var document = order.OrderDocuments.FirstOrDefault(x =>
						x.Order.Id == order.Id && _orderDocumentTypesForSendBill.Contains(x.Type));
					if(document == null)
					{
						_logger.LogWarning("У заказа {OrderId} не найден счет для отправки", order.Id);
						continue;
					}

					if(orderUow.GetAll<InformalEdoRequest>().Any(x => x.SourceDocumentId == document.Id
						&& (x.Task == null || x.Task.Status != EdoTaskStatus.Cancelled)))
					{
						continue;
					}

					var request = BillEdoRequestFactory.CreatePending(document.Type, document.Id, order);
					await _billEdoRequestSender.SendAsync(orderUow, request, EdoRequestSource.None, cancellationToken);
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Ошибка подготовки заявки счета заказа №{OrderId}", orderId);
				}
			}
		}

		private async Task PreparePendingBillsForSend(IUnitOfWork uow, CancellationToken cancellationToken)
		{
			var billTypes = new[] { OrderDocumentType.Bill, OrderDocumentType.SpecialBill,
				OrderDocumentType.BillWSForDebt, OrderDocumentType.BillWSForAdvancePayment, OrderDocumentType.BillWSForPayment };

			var requestIds = uow.GetAll<InformalEdoRequest>()
				.Where(x => billTypes.Contains(x.OrderDocumentType)
					&& x.Task == null)
				.Select(x => x.Id)
				.ToList();

			foreach(var requestId in requestIds)
			{
				using var requestUow = _unitOfWorkFactory.CreateWithoutRoot("Публикация заявки счета ЭДО");
				try
				{
					var request = requestUow.GetById<InformalEdoRequest>(requestId);
					if(request == null || request.Task != null)
					{
						continue;
					}

					await _billEdoRequestSender.SendAsync(requestUow, request, request.Source, cancellationToken);
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Ошибка публикации заявки счета ЭДО №{RequestId}", requestId);
				}
			}
		}
	}
}
