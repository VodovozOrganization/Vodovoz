using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NHibernate;
using NHibernate.Linq;
using NHibernate.Type;
using QS.DomainModel.UoW;
using Vodovoz.Core.Data.NHibernate.Extensions;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.Documents;
using VodovozBusiness.EntityRepositories.Edo;
using VodovozBusiness.Nodes;

namespace Vodovoz.Infrastructure.Persistance.Edo
{
	public class EdoDocflowRepository : IEdoDocflowRepository
	{
		/// <inheritdoc />
		public IList<EdoDockflowData> GetEdoDocflowDataByOrderWithoutShipmentId(
			IUnitOfWork uow, int documentId, OrderDocumentType documentType)
		{
			IQueryable<int> requestIds;
			switch(documentType)
			{
				case OrderDocumentType.BillWSForDebt:
					requestIds = uow.Session.Query<BillWithoutShipmentForDebtEdoRequest>()
						.Where(x => x.OrderWithoutShipmentForDebt.Id == documentId)
						.Select(x => x.Id);
					break;
				case OrderDocumentType.BillWSForAdvancePayment:
					requestIds = uow.Session.Query<BillWithoutShipmentForAdvancePaymentEdoRequest>()
						.Where(x => x.OrderWithoutShipmentForAdvancePayment.Id == documentId)
						.Select(x => x.Id);
					break;
				case OrderDocumentType.BillWSForPayment:
					requestIds = uow.Session.Query<BillWithoutShipmentForPaymentEdoRequest>()
						.Where(x => x.OrderWithoutShipmentForPayment.Id == documentId)
						.Select(x => x.Id);
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(documentType), documentType, "Требуется тип счета без отгрузки");
			}

			var result = (
				from request in uow.Session.Query<InformalEdoRequest>()
				join task in uow.Session.Query<OrderDocumentEdoTask>() on request.Task.Id equals task.Id into tasks
				from task in tasks.DefaultIfEmpty()
				join document in uow.Session.Query<OutgoingInformalEdoDocument>() on task.Id equals document.InformalDocumentTaskId into documents
				from document in documents.DefaultIfEmpty()
				join docflow in uow.Session.Query<TaxcomDocflow>() on document.Id equals docflow.EdoDocumentId into docflows
				from docflow in docflows.DefaultIfEmpty()

				where requestIds.Contains(request.Id)
				orderby request.Time descending
				select new EdoDockflowData
				{
					IsNewDockflow = true,
					EdoDocumentType = EdoDocumentType.InformalOrderDocument,
					EdoRequestCreationTime = request.Time,
					TaskId = task == null ? default(int?) : task.Id,
					EdoTaskStatus = task == null ? EdoTaskStatus.Waiting : task.Status,
					EdoDocumentStatus = document == null ? default(EdoDocumentStatus?) : document.Status,
					DocFlowId = docflow == null ? default : docflow.DocflowId,
					TaxcomDocflowCreationTime = docflow == null ? default(DateTime?) : docflow.CreationTime,
					IsReceived = docflow != null && docflow.IsReceived,
					EdoDocFlowStatus = docflow == null
						? (task == null ? EdoDocFlowStatus.PreparingToSend : default(EdoDocFlowStatus?)) : docflow.DocFlowState,
					ErrorDescription = docflow == null ? default : docflow.ErrorMessage
				}
			).ToList();

			foreach(var data in result)
			{
				data.OrderDocumentType = documentType;
			}

			return result;
		}

		public IList<EdoDockflowData> GetEdoDocflowDataByOrderId(IUnitOfWork uow, int orderId)
		{
			var data = (
				from orderEdoRequest in uow.Session.Query<FormalEdoRequest>()
				join documentEdoTask in uow.Session.Query<DocumentEdoTask>() on orderEdoRequest.Task.Id equals documentEdoTask.Id
				join oed in uow.Session.Query<OrderEdoDocument>() on documentEdoTask.Id equals oed.DocumentTaskId into orderEdoDocuments
				from orderEdoDocument in orderEdoDocuments.DefaultIfEmpty()
				join td in uow.Session.Query<TaxcomDocflow>() on orderEdoDocument.Id equals td.EdoDocumentId into taxcomDocflows
				from taxcomDocflow in taxcomDocflows.DefaultIfEmpty()
				where
					orderEdoRequest.Order.Id == orderId

				select new EdoDockflowData
				{
					OrderId = orderEdoRequest.Order.Id,
					DocFlowId = taxcomDocflow == null ? default : taxcomDocflow.DocflowId,
					EdoRequestCreationTime = orderEdoRequest.Time,
					TaxcomDocflowCreationTime = taxcomDocflow == null ? default(DateTime?) : taxcomDocflow.CreationTime,
					EdoDocFlowStatus = taxcomDocflow == null ? default(EdoDocFlowStatus?) : taxcomDocflow.DocFlowState,
					IsReceived = taxcomDocflow != null && taxcomDocflow.IsReceived,
					ErrorDescription = taxcomDocflow == null ? default : taxcomDocflow.ErrorMessage,
					IsNewDockflow = true,
					EdoDocumentType = orderEdoDocument == null ? default(EdoDocumentType?) : orderEdoDocument.DocumentType,
					EdoTaskStatus = documentEdoTask == null ? default(EdoTaskStatus?) : documentEdoTask.Status,
					EdoDocumentStatus = orderEdoDocument == null ? default(EdoDocumentStatus?) : orderEdoDocument.Status
				}
			).ToList();

			var informalDocumentsData = (
				from edoRequest in uow.Session.Query<OrderDocumentInformalEdoRequest>()
				join et in uow.Session.Query<OrderDocumentEdoTask>() on edoRequest.Task.Id equals et.Id into informalTasks
				from edoTask in informalTasks.DefaultIfEmpty()
				join bd in uow.Session.Query<BillDocumentEntity>() on edoRequest.OrderDocument.Id equals bd.Id into billDocuments
				from billDocument in billDocuments.DefaultIfEmpty()
				join sbd in uow.Session.Query<SpecialBillDocumentEntity>() on edoRequest.OrderDocument.Id equals sbd.Id
					into specialBillDocuments
				from specialBillDocument in specialBillDocuments.DefaultIfEmpty()
				join etd in uow.Session.Query<EquipmentTransferDocumentEntity>() on edoRequest.OrderDocument.Id equals etd.Id
					into equipmentTransferDocuments
				from equipmentTransferDocument in equipmentTransferDocuments.DefaultIfEmpty()
				join oid in uow.Session.Query<OutgoingInformalEdoDocument>() on edoTask.Id equals oid.InformalDocumentTaskId into informalEdoDocuments
				from informalEdoDocument in informalEdoDocuments.DefaultIfEmpty()
				join td in uow.Session.Query<TaxcomDocflow>() on informalEdoDocument.Id equals td.EdoDocumentId into taxcomDocflows
				from taxcomDocflow in taxcomDocflows.DefaultIfEmpty()
				where
					edoRequest.Order.Id == orderId

				select new EdoDockflowData
				{
					OrderId = edoRequest.Order.Id,
					DocFlowId = taxcomDocflow == null ? default : taxcomDocflow.DocflowId,
					EdoRequestCreationTime = edoRequest.Time,
					TaxcomDocflowCreationTime = taxcomDocflow == null ? default(DateTime?) : taxcomDocflow.CreationTime,
					EdoDocFlowStatus = taxcomDocflow == null
						? (edoTask == null ? EdoDocFlowStatus.PreparingToSend : default(EdoDocFlowStatus?)) : taxcomDocflow.DocFlowState,
					IsReceived = taxcomDocflow != null && taxcomDocflow.IsReceived,
					ErrorDescription = taxcomDocflow == null ? default : taxcomDocflow.ErrorMessage,
					IsNewDockflow = true,
					EdoDocumentType = EdoDocumentType.InformalOrderDocument,
					TaskId = edoTask == null ? default(int?) : edoTask.Id,
					EdoTaskStatus = edoTask == null ? default(EdoTaskStatus?) : edoTask.Status,
					EdoDocumentStatus = informalEdoDocument == null ? default(EdoDocumentStatus?) : informalEdoDocument.Status,
					OrderDocumentType = billDocument != null
						? OrderDocumentType.Bill
						: specialBillDocument != null
							? OrderDocumentType.SpecialBill
							: equipmentTransferDocument != null
								? OrderDocumentType.EquipmentTransfer
								: default(OrderDocumentType?)
				}
			).ToList();

			return data.Concat(informalDocumentsData).ToList();
		}

		public IList<EdoDockflowData> GetEdoDocflowDataByClientId(IUnitOfWork uow, int clientId, int? maxResults = null)
		{
			var formalDocumentsData = GetFormalEdoDocflowDataByClientId(uow, clientId, maxResults);
			var informalDocumentsData = GetInformalEdoDocflowDataByClientId(uow, clientId, maxResults);

			return formalDocumentsData.Concat(informalDocumentsData).ToList();
		}

		private IList<EdoDockflowData> GetFormalEdoDocflowDataByClientId(IUnitOfWork uow, int clientId, int? maxResults = null)
		{
			var maxResultsClause = maxResults.HasValue ? "limit :max_results" : string.Empty;
			var sql = $@"
select
	ecr.order_id as :order_id,
	td.docflow_id as :docflow_id,
	et.id as :task_id,
	et.`type` as :task_type,
	et.document_task_stage as :task_upd_stage,
	et.receipt_status as :task_receipt_stage,
	et.tender_task_stage as :task_tender_stage,
	et.cancellation_reason as :cancellation_reason,
	ecr.`time` as :edo_request_creation_time,
	td.creation_time as :taxcom_docflow_creation_time,
	td.state as :edo_docflow_status,
	if(td.id is null, 0, td.is_received) as :is_received,
	td.error_message as :error_description,
	1 as :is_new_dockflow,
	eod.document_type as :edo_document_type,
	et.status as :edo_task_status,
	eod.status as :edo_document_status,
	null as :order_document_type
from (
	select
		ecr.order_id,
		ecr.order_task_id,
		ecr.`time`
	from edo_customer_requests ecr
	join orders o on o.id = ecr.order_id
	where o.client_id = :client_id
	order by ecr.`time` desc
	{maxResultsClause}
) ecr
join edo_tasks et on et.id = ecr.order_task_id and et.`type` = 'Document'
left join edo_outgoing_documents eod on eod.document_task_id = et.id and eod.`type` = 'Order'
left join taxcom_docflows td on td.edo_document_id = eod.id
order by ecr.`time` desc
";

			var query = CreateEdoDockflowDataQuery(uow, sql, clientId, maxResults);

			return query.List<EdoDockflowData>();
		}

		private IList<EdoDockflowData> GetInformalEdoDocflowDataByClientId(IUnitOfWork uow, int clientId, int? maxResults = null)
		{
			var maxResultsClause = maxResults.HasValue ? "limit :max_results" : string.Empty;
			var sql = $@"
select
	eir.order_id as :order_id,
	td.docflow_id as :docflow_id,
	et.id as :task_id,
	et.`type` as :task_type,
	et.document_task_stage as :task_upd_stage,
	et.receipt_status as :task_receipt_stage,
	et.tender_task_stage as :task_tender_stage,
	et.cancellation_reason as :cancellation_reason,
	eir.`time` as :edo_request_creation_time,
	td.creation_time as :taxcom_docflow_creation_time,
	td.state as :edo_docflow_status,
	if(td.id is null, 0, td.is_received) as :is_received,
	td.error_message as :error_description,
	1 as :is_new_dockflow,
	eod.document_type as :edo_document_type,
	et.status as :edo_task_status,
	eod.status as :edo_document_status,
	od.type as :order_document_type
from (
	select
		eir.order_id,
		eir.order_document_task_id,
		eir.order_document_id,
		eir.`time`
	from edo_informal_requests eir
	join orders o on o.id = eir.order_id
	where o.client_id = :client_id
	order by eir.`time` desc
	{maxResultsClause}
) eir
left join order_documents od on od.id = eir.order_document_id
join edo_tasks et on et.id = eir.order_document_task_id and et.`type` = 'InformalOrderDocument'
left join edo_outgoing_documents eod on eod.informal_document_task_id = et.id and eod.`type` = 'InformalOrderDocument'
left join taxcom_docflows td on td.edo_document_id = eod.id
order by eir.`time` desc
";

			var query = CreateEdoDockflowDataQuery(uow, sql, clientId, maxResults);

			return query.List<EdoDockflowData>();
		}

		private IQuery CreateEdoDockflowDataQuery(IUnitOfWork uow, string sql, int clientId, int? maxResults)
		{
			var query = uow.Session.CreateSQLQuery(sql)
				.MapParametersToNode<EdoDockflowData>()
				.Map("order_id", x => x.OrderId, NHibernateUtil.Int32)
				.Map("docflow_id", x => x.DocFlowId, NHibernateUtil.Guid)
				.Map("task_id", x => x.TaskId, NHibernateUtil.Int32)
				.Map("task_type", x => x.TaskType, new EnumStringType<EdoTaskType>())
				.Map("task_upd_stage", x => x.TaskUpdStage, new EnumStringType<DocumentEdoTaskStage>())
				.Map("task_receipt_stage", x => x.TaskReceiptStage, new EnumStringType<EdoReceiptStatus>())
				.Map("task_tender_stage", x => x.TaskTenderStage, new EnumStringType<TenderEdoTaskStage>())
				.Map("cancellation_reason", x => x.CancellationReason, NHibernateUtil.String)
				.Map("edo_request_creation_time", x => x.EdoRequestCreationTime, NHibernateUtil.DateTime)
				.Map("taxcom_docflow_creation_time", x => x.TaxcomDocflowCreationTime, NHibernateUtil.DateTime)
				.Map("edo_docflow_status", x => x.EdoDocFlowStatus, new EnumStringType<EdoDocFlowStatus>())
				.Map("is_received", x => x.IsReceived, NHibernateUtil.Boolean)
				.Map("error_description", x => x.ErrorDescription, NHibernateUtil.String)
				.Map("is_new_dockflow", x => x.IsNewDockflow, NHibernateUtil.Boolean)
				.Map("edo_document_type", x => x.EdoDocumentType, new EnumStringType<EdoDocumentType>())
				.Map("edo_task_status", x => x.EdoTaskStatus, new EnumStringType<EdoTaskStatus>())
				.Map("edo_document_status", x => x.EdoDocumentStatus, new EnumStringType<EdoDocumentStatus>())
				.Map("order_document_type", x => x.OrderDocumentType, new EnumStringType<OrderDocumentType>())
				.SetResultTransformer()
				.SetParameter("client_id", clientId);

			if(maxResults.HasValue)
			{
				query.SetParameter("max_results", maxResults.Value);
				query.SetMaxResults(maxResults.Value);
			}

			return query;
		}

		public IList<EdoDockflowData> GetOldEdoDocflowDataByClientId(IUnitOfWork uow, int clientId, int? maxResults = null)
		{
			var query =
				from edoContainer in uow.Session.Query<EdoContainer>()
				where edoContainer.Counterparty.Id == clientId
					&& !edoContainer.IsIncoming
				orderby edoContainer.Created descending
				select new EdoDockflowData
				{
					OrderId = edoContainer.Order == null ? default(int?) : edoContainer.Order.Id,
					DocFlowId = edoContainer.DocFlowId,
					OldEdoDocumentType = edoContainer.Type,
					EdoDocFlowStatus = edoContainer.EdoDocFlowStatus,
					IsReceived = edoContainer.Received,
					ErrorDescription = edoContainer.ErrorDescription,
					OrderWithoutShipmentForAdvancePaymentId = edoContainer.OrderWithoutShipmentForAdvancePayment == null
						? default(int?)
						: edoContainer.OrderWithoutShipmentForAdvancePayment.Id,
					OrderWithoutShipmentForDebtId = edoContainer.OrderWithoutShipmentForDebt == null
						? default(int?)
						: edoContainer.OrderWithoutShipmentForDebt.Id,
					OrderWithoutShipmentForPaymentId = edoContainer.OrderWithoutShipmentForPayment == null
						? default(int?)
						: edoContainer.OrderWithoutShipmentForPayment.Id,
					TaxcomDocflowCreationTime = edoContainer.Created,
					IsNewDockflow = false
				};

			if(maxResults.HasValue)
			{
				query = query.Take(maxResults.Value);
			}

			return query.ToList();
		}

		/// <inheritdoc/>
		public async Task<IEnumerable<int>> GetNotProcessedDriversScannedCodesRouteListAddressIds(
			IUnitOfWork uow,
			CancellationToken cancellationToken)
		{
			var query =
				from driversScannedCode in uow.Session.Query<DriversScannedTrueMarkCode>()
				where
					driversScannedCode.DriversScannedTrueMarkCodeStatus == DriversScannedTrueMarkCodeStatus.None
					|| (driversScannedCode.DriversScannedTrueMarkCodeStatus == DriversScannedTrueMarkCodeStatus.Error
						&& driversScannedCode.DriversScannedTrueMarkCodeError == DriversScannedTrueMarkCodeError.TrueMarkApiRequestError)
				select driversScannedCode.RouteListAddressId;

			return await query.Distinct().ToListAsync(cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<IEnumerable<DriversScannedCodeDataNode>> GetNotProcessedDriversScannedCodesDataByRouteListItemId(
			IUnitOfWork uow,
			int routeListItemId,
			CancellationToken cancellationToken)
		{
			var query =
				from driversScannedCode in uow.Session.Query<DriversScannedTrueMarkCode>()
				join orderItem in uow.Session.Query<OrderItemEntity>() on driversScannedCode.OrderItemId equals orderItem.Id
				where
					(driversScannedCode.DriversScannedTrueMarkCodeStatus == DriversScannedTrueMarkCodeStatus.None
					|| (driversScannedCode.DriversScannedTrueMarkCodeStatus == DriversScannedTrueMarkCodeStatus.Error
						&& driversScannedCode.DriversScannedTrueMarkCodeError == DriversScannedTrueMarkCodeError.TrueMarkApiRequestError))
					&& driversScannedCode.RouteListAddressId == routeListItemId
				select new DriversScannedCodeDataNode
				{
					DriversScannedCode = driversScannedCode,
					OrderItem = orderItem
				};

			return await query.ToListAsync(cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<IEnumerable<FormalEdoRequest>> GetOrderEdoRequestsByOrderId(IUnitOfWork uow, int orderId, CancellationToken cancellationToken)
		{
			var orderEdoRequests = await uow.Session.Query<FormalEdoRequest>()
				.Where(x => x.Order.Id == orderId)
				.ToListAsync(cancellationToken);

			return orderEdoRequests;
		}

		public TaxcomDocflow GetLastTaxcomDocflowByOrderId(IUnitOfWork uow, int orderId)
		{
			TaxcomDocflow taxcomDocflowAlias = null;
			OrderEdoDocument outgoingEdoDocumentAlias = null;
			EdoTask edoTaskAlias = null;
			FormalEdoRequest formalEdoRequestAlias = null;

			var taxcomDocflow = uow.Session.QueryOver(() => taxcomDocflowAlias)
				.JoinEntityAlias(() => outgoingEdoDocumentAlias, () => outgoingEdoDocumentAlias.Id == taxcomDocflowAlias.EdoDocumentId)
				.JoinEntityAlias(() => edoTaskAlias, () => edoTaskAlias.Id == outgoingEdoDocumentAlias.DocumentTaskId)
				.JoinEntityAlias(() => formalEdoRequestAlias, () => formalEdoRequestAlias.Task.Id == edoTaskAlias.Id)
				.Where(() => formalEdoRequestAlias.Order.Id == orderId)
				.OrderByAlias(() => taxcomDocflowAlias.CreationTime).Desc
				.Take(1)
				.SingleOrDefault();

			return taxcomDocflow;
		}

		public IEnumerable<SaveCodesEdoTask> GetClientSavedToPoolDocumentTaskIdsForResend(
			IUnitOfWork uow,
			int counterpartyId,
			IEnumerable<OrderStatus> excludedOrderStatuses)
		{
			var tasks = uow.Session.Query<SaveCodesEdoTask>();

			return tasks
				.Where(task =>
					task.Status == EdoTaskStatus.Completed
					&& task.FormalEdoRequest.Order.Client.Id == counterpartyId
					&& !excludedOrderStatuses.Contains(task.FormalEdoRequest.Order.OrderStatus)
					&& !tasks.Any(otherTask =>
						otherTask.FormalEdoRequest.Order.Id == task.FormalEdoRequest.Order.Id
						&& otherTask.Id > task.Id))
				.ToList();
		}

		public IEnumerable<ReceiptEdoTask> GetClientSavedToPoolReceiptTaskIdsForResend(
			IUnitOfWork uow,
			int counterpartyId,
			IEnumerable<OrderStatus> excludedOrderStatuses)
		{
			var tasks = uow.Session.Query<ReceiptEdoTask>();

			return tasks
				.Where(task =>
					task.ReceiptStatus == EdoReceiptStatus.SavedToPool
					&& task.Status == EdoTaskStatus.Completed
					&& task.FormalEdoRequest.Order.Client.Id == counterpartyId
					&& !excludedOrderStatuses.Contains(task.FormalEdoRequest.Order.OrderStatus)
					&& !tasks.Any(otherTask =>
						otherTask.FormalEdoRequest.Order.Id ==
							task.FormalEdoRequest.Order.Id
						&& otherTask.Id > task.Id))
				.ToList();
		}

		public IEnumerable<int> GetClientOrdersWithoutEdoRequestsForUpdResend(IUnitOfWork uow, int counterpartyId)
		{
			var availableOrderStatuses = new[]
			{
				OrderStatus.OnTheWay,
				OrderStatus.Shipped,
				OrderStatus.UnloadingOnStock,
				OrderStatus.Closed
			};

			var orders =
				from order in uow.Session.Query<OrderEntity>()
				join defaultEdoAccount in uow.Session.Query<CounterpartyEdoAccountEntity>()
					on new
					{
						CounterpartyId = order.Client.Id,
						OrganizationId = (int?)order.Contract.Organization.Id,
						IsDefault = true
					}
					equals new
					{
						CounterpartyId = defaultEdoAccount.Counterparty.Id,
						defaultEdoAccount.OrganizationId,
						defaultEdoAccount.IsDefault
					}
				where
					order.Client.Id == counterpartyId
					&& order.PaymentType == PaymentType.Cashless
					&& order.Client.IsNewEdoProcessing
					&& !order.Client.IsNotSendDocumentsByEdo
					&& defaultEdoAccount.ConsentForEdoStatus == ConsentForEdoStatus.Agree
					&& availableOrderStatuses.Contains(order.OrderStatus)
					&& (order.Client.OrderStatusForSendingUpd == OrderStatusForSendingUpd.EnRoute
						|| order.OrderStatus != OrderStatus.OnTheWay)
					&& (uow.Session.Query<UPDDocumentEntity>().Any(document => document.Order.Id == order.Id)
						|| uow.Session.Query<SpecialUPDDocumentEntity>().Any(document => document.Order.Id == order.Id))
					&& !uow.Session.Query<FormalEdoRequest>().Any(request =>
						request.Order.Id == order.Id
						&& request.DocumentType == EdoDocumentType.UPD)
					&& !uow.Session.Query<EdoContainerEntity>().Any(container =>
						container.Order.Id == order.Id
						&& container.Type == DocumentContainerType.Upd
						&& !container.IsIncoming)
				select order;

			return orders
				.Select(order => order.Id)
				.ToList()
				.Distinct();
		}
	}
}
