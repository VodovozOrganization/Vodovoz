using NHibernate;
using NHibernate.Criterion;
using NHibernate.Linq;
using NHibernate.SqlCommand;
using NHibernate.Transform;
using NHibernate.Type;
using NLog;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.NHibernate.Extensions;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Organizations;
using Vodovoz.Core.Domain.Rules.Edo;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Data.NHibernate.Repositories.Edo
{
	public class EdoRepository : IEdoRepository
	{
		private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly CanProcessOrSendEdoByClosingAccountingDate _canProcessOrSendEdo;

		public EdoRepository(
			IUnitOfWorkFactory uowFactory,
			CanProcessOrSendEdoByClosingAccountingDate canProcessOrSendEdo)
		{
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_canProcessOrSendEdo = canProcessOrSendEdo ?? throw new ArgumentNullException(nameof(canProcessOrSendEdo));
		}

		public async Task<IEnumerable<OrganizationEntity>> GetEdoOrganizationsAsync(CancellationToken cancellationToken)
		{
			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				var result = await uow.Session.QueryOver<OrganizationEntity>()
					.Where(x => x.OrganizationEdoType != OrganizationEdoType.WithoutEdo)
					.ListAsync(cancellationToken);

				return result;
			}
		}

		/// <inheritdoc/>
		public Task<IList<int>> GetFiscalDocumentIdsForQueueStatusSync(
			IUnitOfWork uow,
			IReadOnlyCollection<FiscalDocumentStatus> statuses,
			DateTime statusChangedBefore,
			DateTime statusChangedNotBefore,
			CancellationToken cancellationToken)
		{
			if(statuses == null || statuses.Count == 0)
			{
				return Task.FromResult<IList<int>>(new List<int>());
			}

			ReceiptEdoTask taskAlias = null;
			EdoFiscalDocument edoFiscalDocument = null;

			return uow.Session.QueryOver(() => edoFiscalDocument)
				.JoinAlias(x => x.ReceiptEdoTask, () => taskAlias)
				.Where(Restrictions.On(() => edoFiscalDocument.Status).IsIn(statuses.ToArray()))
				.And(() => taskAlias.Status != EdoTaskStatus.Completed)
				.And(() => taskAlias.Status != EdoTaskStatus.Cancelled)
				.And(() =>
					(edoFiscalDocument.StatusChangeTime < statusChangedBefore
						&& edoFiscalDocument.StatusChangeTime >= statusChangedNotBefore)
					|| (edoFiscalDocument.StatusChangeTime == null
						&& edoFiscalDocument.CreationTime < statusChangedBefore
						&& edoFiscalDocument.CreationTime >= statusChangedNotBefore))
				.Select(Projections.Property(() => edoFiscalDocument.Id))
				.ListAsync<int>(cancellationToken);
		}

		/// <inheritdoc/>
		public Task<IList<ProblematicFiscalDocumentNode>> GetProblematicFiscalDocumentsForQueueSummary(
			IUnitOfWork uow,
			IReadOnlyCollection<FiscalDocumentStatus> stalledStatuses,
			IReadOnlyCollection<FiscalDocumentStatus> failedStatuses,
			DateTime stalledBefore,
			DateTime lookbackFrom,
			CancellationToken cancellationToken)
		{
			var hasStalledStatuses = stalledStatuses != null && stalledStatuses.Count > 0;
			var hasFailedStatuses = failedStatuses != null && failedStatuses.Count > 0;

			if(!hasStalledStatuses && !hasFailedStatuses)
			{
				return Task.FromResult<IList<ProblematicFiscalDocumentNode>>(new List<ProblematicFiscalDocumentNode>());
			}

			ReceiptEdoTask taskAlias = null;
			FormalEdoRequest formalRequestAlias = null;
			EdoFiscalDocument edoFiscalDocument = null;
			ProblematicFiscalDocumentNode resultAlias = null;

			var statusDisjunction = Restrictions.Disjunction();

			if(hasStalledStatuses)
			{
				statusDisjunction.Add(
					Restrictions.Conjunction()
						.Add(Restrictions.On(() => edoFiscalDocument.Status).IsIn(stalledStatuses.ToArray()))
						.Add(Restrictions.Disjunction()
							.Add(Restrictions.Where(() =>
								edoFiscalDocument.StatusChangeTime < stalledBefore
								&& edoFiscalDocument.StatusChangeTime >= lookbackFrom))
							.Add(Restrictions.Where(() =>
								edoFiscalDocument.StatusChangeTime == null
								&& edoFiscalDocument.CreationTime < stalledBefore
								&& edoFiscalDocument.CreationTime >= lookbackFrom))));
			}

			if(hasFailedStatuses)
			{
				statusDisjunction.Add(
					Restrictions.Conjunction()
						.Add(Restrictions.On(() => edoFiscalDocument.Status).IsIn(failedStatuses.ToArray()))
						.Add(Restrictions.Disjunction()
							.Add(Restrictions.Where(() =>
								edoFiscalDocument.StatusChangeTime >= lookbackFrom))
							.Add(Restrictions.Where(() =>
								edoFiscalDocument.StatusChangeTime == null
								&& edoFiscalDocument.CreationTime >= lookbackFrom))));
			}

			return uow.Session.QueryOver(() => edoFiscalDocument)
				.JoinAlias(x => x.ReceiptEdoTask, () => taskAlias)
				.Left.JoinAlias(() => taskAlias.FormalEdoRequest, () => formalRequestAlias)
				.Where(() => taskAlias.Status != EdoTaskStatus.Completed)
				.And(() => taskAlias.Status != EdoTaskStatus.Cancelled)
				.And(statusDisjunction)
				.SelectList(list => list
					.Select(() => edoFiscalDocument.Id).WithAlias(() => resultAlias.DocumentId)
					.Select(() => edoFiscalDocument.DocumentNumber).WithAlias(() => resultAlias.DocumentNumber)
					.Select(() => edoFiscalDocument.Status).WithAlias(() => resultAlias.Status)
					.Select(() => edoFiscalDocument.CreationTime).WithAlias(() => resultAlias.CreationTime)
					.Select(() => edoFiscalDocument.StatusChangeTime).WithAlias(() => resultAlias.StatusChangeTime)
					.Select(() => edoFiscalDocument.FailureMessage).WithAlias(() => resultAlias.FailureMessage)
					.Select(() => taskAlias.Id).WithAlias(() => resultAlias.EdoTaskId)
					.Select(() => taskAlias.CashboxId).WithAlias(() => resultAlias.CashboxId)
					.Select(() => formalRequestAlias.Order.Id).WithAlias(() => resultAlias.OrderId))
				.TransformUsing(Transformers.AliasToBean<ProblematicFiscalDocumentNode>())
				.ListAsync<ProblematicFiscalDocumentNode>(cancellationToken);
		}

		/// <inheritdoc/>
		public Task<IList<int>> GetFailedFiscalDocumentIdsForReprocessing(
			IUnitOfWork uow,
			DateTime startDate,
			DateTime endDate,
			DateTime closedPeriodDate,
			CancellationToken cancellationToken)
		{
			ReceiptEdoTask taskAlias = null;
			FormalEdoRequest formalRequestAlias = null;
			OrderEntity orderAlias = null;
			EdoFiscalDocument edoFiscalDocument = null;

			return uow.Session.QueryOver(() => edoFiscalDocument)
				.JoinAlias(x => x.ReceiptEdoTask, () => taskAlias)
				.Left.JoinAlias(() => taskAlias.FormalEdoRequest, () => formalRequestAlias)
				.Left.JoinAlias(() => formalRequestAlias.Order, () => orderAlias)
				.Where(() => edoFiscalDocument.Status == FiscalDocumentStatus.Failed)
				.And(() => edoFiscalDocument.CreationTime >= startDate)
				.And(() => (edoFiscalDocument.StatusChangeTime <= endDate && edoFiscalDocument.StatusChangeTime >= startDate)
					|| (edoFiscalDocument.StatusChangeTime == null && edoFiscalDocument.CreationTime <= endDate))
				.And(() => taskAlias.Status != EdoTaskStatus.Completed)
				.And(() => taskAlias.Status != EdoTaskStatus.Cancelled)
				.And(Restrictions.Disjunction()
					.Add(Restrictions.Where(() => orderAlias.DeliveryDate >= closedPeriodDate.Date))
					.Add(Restrictions.And(
						Restrictions.IsNull(Projections.Property(() => orderAlias.DeliveryDate)),
						Restrictions.Where(() => edoFiscalDocument.CheckoutTime >= closedPeriodDate.Date))))
				.Select(Projections.Property(() => edoFiscalDocument.Id))
				.ListAsync<int>(cancellationToken);
		}

		public async Task<IEnumerable<GtinEntity>> GetGtinsAsync(CancellationToken cancellationToken)
		{
			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				var result = await uow.Session.QueryOver<GtinEntity>()
					.OrderBy(g => g.Priority).Asc
					.ListAsync(cancellationToken);

				return result;
			}
		}

		public async Task<GtinEntity> GetGtinByGtinNumberAsync(string gtinNumber, CancellationToken cancellationToken = default)
		{
			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				var result = await uow.Session.QueryOver<GtinEntity>()
					.Where(g => g.GtinNumber == gtinNumber)
					.SingleOrDefaultAsync(cancellationToken);
				return result;
			}
		}

		public async Task<IEnumerable<GroupGtinEntity>> GetGroupGtinsAsync(CancellationToken cancellationToken)
		{
			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				var result = await uow.Session.QueryOver<GroupGtinEntity>()
					.ListAsync(cancellationToken);

				return result;
			}
		}

		public async Task<bool> HasReceiptOnSumToday(decimal sum, CancellationToken cancellationToken)
		{
			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				FiscalMoneyPosition fiscalMoneyPositionAlias = null;
				EdoFiscalDocument fiscalDocumentAlias = null;

				var query = uow.Session.QueryOver(() => fiscalDocumentAlias)
					.JoinAlias(() => fiscalDocumentAlias.MoneyPositions, () => fiscalMoneyPositionAlias, JoinType.LeftOuterJoin)
					.Where(() => fiscalMoneyPositionAlias.Sum == sum)
					.Where(() => fiscalDocumentAlias.Index == 0)
					.WhereRestrictionOn(() => fiscalDocumentAlias.Status).IsIn(new[] { FiscalDocumentStatus.Printed, FiscalDocumentStatus.WaitForCallback, FiscalDocumentStatus.Completed })
					.Where(Restrictions.Eq(
						Projections.SqlFunction("DATE", NHibernateUtil.Date, Projections.Property(() => fiscalDocumentAlias.CheckoutTime)),
						DateTime.Today)
					)
					.ToRowCountQuery();

				var count = await query.SingleOrDefaultAsync<int>(cancellationToken);
				return count > 0;
			}
		}

		public IEnumerable<OrderEdoTask> GetEdoTaskByOrder(
			IUnitOfWork uow,
			int orderId
			)
		{
			FormalEdoRequest edoRequestAlias = null;
			OrderEdoTask orderEdoTaskAlias = null;

			var edoTasks = uow.Session.QueryOver(() => orderEdoTaskAlias)
				.Left.JoinAlias(() => orderEdoTaskAlias.FormalEdoRequest, () => edoRequestAlias)
				.Where(() => edoRequestAlias.Order.Id == orderId)
				.Where(() => edoRequestAlias.DocumentType == EdoDocumentType.UPD)
				.List()
				;
			return edoTasks;
		}

		public IEnumerable<OrderEdoTaskNode> GetEdoTasksForOrder(IUnitOfWork uow, int orderId)
		{
			FormalEdoRequest edoRequestAlias = null;
			OrderEdoTask orderEdoTaskAlias = null;
			OrderEdoTaskNode resultAlias = null;

			var edoTasks = uow.Session.QueryOver(() => orderEdoTaskAlias)
				.Left.JoinAlias(() => orderEdoTaskAlias.FormalEdoRequest, () => edoRequestAlias)
				.Where(() => edoRequestAlias.Order.Id == orderId)
				.SelectList(list => list
					.Select(() => edoRequestAlias.Time).WithAlias(() => resultAlias.RequestTime)
					.Select(() => edoRequestAlias.Source).WithAlias(() => resultAlias.RequestSource)
					.Select(() => orderEdoTaskAlias.Id).WithAlias(() => resultAlias.EdoTaskId)
					.Select(() => orderEdoTaskAlias.Status).WithAlias(() => resultAlias.EdoTaskStatus)
					.Select(Projections.SqlProjection(
						"{alias}.`type` as EdoTaskType",
						new[] { "EdoTaskType" },
						new IType[] { NHibernateUtil.String }
					)).WithAlias(() => resultAlias.EdoTaskTypeName)
				)
				.TransformUsing(Transformers.AliasToBean<OrderEdoTaskNode>())
				.List<OrderEdoTaskNode>()
				;
			return edoTasks;
		}

		public bool HasEdoDocflowDiscrepancyForOrder(IUnitOfWork uow, int orderId)
		{
			OrderEdoDocument orderEdoDocumentAlias = null; 
			FormalEdoRequest edoRequestAlias = null;

			var discrepancies = uow.Session.QueryOver(() => orderEdoDocumentAlias)
				.JoinEntityAlias(() => edoRequestAlias,
					() => edoRequestAlias.Task.Id == orderEdoDocumentAlias.DocumentTaskId,
					JoinType.LeftOuterJoin
				)
				.Where(() => edoRequestAlias.Order.Id == orderId)
				.Select(x => x.DiscrepancyState)
				.List<EdoDiscrepancyState>();

			return discrepancies.Any(x => x == EdoDiscrepancyState.Active);
		}

		public IEnumerable<EdoDocflowForOrderNode> GetEdoDocflowsForOrder(IUnitOfWork uow, int orderId)
		{
			var sql = @"
select
	eod.document_task_id as :document_task_id,
	eod.transfer_task_id as :transfer_task_id,
	eod.edo_type as :edo_type,
	td.id as :taxcom_document_id,
	td.docflow_id as :taxcom_docflow_id,
	td.state as :last_taxcom_state
from taxcom_docflows td
left join edo_outgoing_documents eod on eod.id = td.edo_document_id
left join edo_customer_requests ecr on ecr.order_task_id = eod.document_task_id
where eod.`type` = 'Order' and ecr.order_id = :order_id
union all
select
	eod.document_task_id as :document_task_id,
	eod.transfer_task_id as :transfer_task_id,
	eod.edo_type as :edo_type,
	td.id as :taxcom_document_id,
	td.docflow_id as :taxcom_docflow_id,
	td.state as :last_taxcom_state
from taxcom_docflows td
left join edo_outgoing_documents eod on eod.id = td.edo_document_id
left join edo_transfer_requests etr on etr.transfer_edo_task_id = eod.transfer_task_id
left join edo_transfer_request_iterations etri on etri.id = etr.iteration_id
left join edo_customer_requests ecr on ecr.order_task_id = etri.order_edo_task_id
where eod.`type` = 'Transfer' and ecr.order_id = :order_id
;
";

			var query = uow.Session.CreateSQLQuery(sql)
					.MapParametersToNode<EdoDocflowForOrderNode>()
					.Map("document_task_id", x => x.OrderTaskId, NHibernateUtil.Int32)
					.Map("transfer_task_id", x => x.TransferTaskId, NHibernateUtil.Int32)
					.Map("edo_type", x => x.EdoType, new EnumStringType<EdoType>())
					.Map("taxcom_document_id", x => x.TaxcomDocumentId, NHibernateUtil.Int32)
					.Map("taxcom_docflow_id", x => x.TaxcomDocflowId, NHibernateUtil.String)
					.Map("last_taxcom_state", x => x.TaxcomDocflowStatus, new EnumStringType<EdoDocFlowStatus>())
					.SetResultTransformer();

			query.SetParameter("order_id", orderId);
			var result = query.List<EdoDocflowForOrderNode>();

			return result;
		}

		public IEnumerable<OrderEdoDocument> GetOrderEdoDocumentsByOrderId(IUnitOfWork uow, int orderId)
		{
			var edoDocuments = from doc in uow.Session.Query<OrderEdoDocument>()
							   join task in uow.Session.Query<DocumentEdoTask>()
								   on doc.DocumentTaskId equals task.Id
							   join request in uow.Session.Query<FormalEdoRequest>()
								   on task.Id equals request.Task.Id
							   where request.Order.Id == orderId
							   select doc;

			return edoDocuments.ToList();
		}

		public OrderEdoDocument GetOrderEdoDocumentByTaskId(IUnitOfWork uow, int taskId)
		{
			var orderDocument = uow.Session.QueryOver<OrderEdoDocument>()
				.Where(x => x.DocumentTaskId == taskId)
				.SingleOrDefault();

			return orderDocument;
		}

		public TaxcomDocflow GetTaxcomDocflowByDocflowId(IUnitOfWork uow, Guid docflowId)
		{
			TaxcomDocflow taxcomDocflowAlias = null;

			var taxcomDocflow = uow.Session.QueryOver(() => taxcomDocflowAlias)
				.Where(() => taxcomDocflowAlias.DocflowId == docflowId)
				.SingleOrDefault();

			return taxcomDocflow;
		}

		public IList<Guid> GetDocflowIdsStuckInSentOrInProgress(
			IUnitOfWork uow,
			string edoAccount,
			DateTime statusChangedBefore)
		{
			var stuckStatuses = new[]
			{
				EdoDocFlowStatus.Sent,
				EdoDocFlowStatus.InProgress
			};

			var docflowIds =
				from docflow in uow.Session.Query<TaxcomDocflow>()
				join orderDocument in uow.Session.Query<OrderEdoDocument>()
					on docflow.EdoDocumentId equals orderDocument.Id
				join task in uow.Session.Query<DocumentEdoTask>()
					on orderDocument.DocumentTaskId equals task.Id
				join formalRequest in uow.Session.Query<FormalEdoRequest>()
					on task.FormalEdoRequest.Id equals formalRequest.Id
				join order in uow.Session.Query<OrderEntity>()
					on formalRequest.Order.Id equals order.Id
				join settings in uow.Session.Query<TaxcomEdoSettings>()
					on order.Contract.Organization.Id equals settings.OrganizationId
				where stuckStatuses.Contains(docflow.DocFlowState)
					&& docflow.StateChangeTime <= statusChangedBefore
					&& docflow.DocflowId != null
					&& settings.EdoAccount == edoAccount
				select docflow.DocflowId.Value;

			return docflowIds.Distinct().ToList();
		}

		public async Task<IList<TimedOutOrderDocumentTaskNode>> GetTimedOutOrderDocumentTasks(
			IUnitOfWork uow,
			int timeoutDays,
			CancellationToken cancellationToken)
		{
			var thresholdDate = DateTime.Today.AddDays(-timeoutDays);

			var documentOrderTasks =
				from task in uow.Session.Query<DocumentEdoTask>()
					.Fetch(t => t.FormalEdoRequest)
				join orderEdoDocument in uow.Session.Query<OrderEdoDocument>()
					on task.Id equals orderEdoDocument.DocumentTaskId
				join taxcomDocflow in uow.Session.Query<TaxcomDocflow>()
					on orderEdoDocument.Id equals taxcomDocflow.EdoDocumentId
				join formalEdoRequest in uow.Session.Query<FormalEdoRequest>()
					on task.FormalEdoRequest.Id equals formalEdoRequest.Id
				join order in uow.Session.Query<OrderEntity>()
					on formalEdoRequest.Order.Id equals order.Id
				join client in uow.Session.Query<CounterpartyEntity>()
					on order.Client.Id equals client.Id
				join contract in uow.Session.Query<CounterpartyContractEntity>()
					on order.Contract.Id equals contract.Id
				join edoAccount in uow.Session.Query<CounterpartyEdoAccountEntity>()
					on new
					{
						ClientId = client.Id,
						OrganizationId = contract.Organization.Id,
						IsDefault = true
					}
					equals new
					{
						ClientId = edoAccount.Counterparty.Id,
						OrganizationId = edoAccount.OrganizationId ?? 0,
						IsDefault = edoAccount.IsDefault
					}
				join wer in uow.Session.Query<WithdrawalEdoRequest>()
					on order.Id equals wer.Order.Id into withdrawalEdoRequests
				from withdrawalEdoRequest in withdrawalEdoRequests.DefaultIfEmpty()

				let taskItemCodesCount =
					(int?)(from taskItem in uow.Session.Query<EdoTaskItem>()
						   where
						   taskItem.CustomerEdoTask.Id == task.Id
						   && taskItem.ProductCode != null
						   select taskItem.Id)
						   .Count() ?? 0

				where
					task.Status == EdoTaskStatus.InProgress
					&& orderEdoDocument.CreationTime < thresholdDate
					&& (orderEdoDocument.Status == EdoDocumentStatus.Sent
						|| orderEdoDocument.Status == EdoDocumentStatus.InProgress
						&& taxcomDocflow.IsReceived)
					&& orderEdoDocument.AcceptTime == null
					&& order.PaymentType == PaymentType.Cashless
					&& client.PersonType == PersonType.legal
					&& client.ReasonForLeaving == ReasonForLeaving.ForOwnNeeds
					&& edoAccount.ConsentForEdoStatus == ConsentForEdoStatus.Agree
					&& withdrawalEdoRequest.Id == null
					&& taskItemCodesCount > 0

				select new TimedOutOrderDocumentTaskNode
				{
					ClientId = client.Id,
					ClientInn = client.INN,
					RegistrationInChestnyZnakStatus = client.RegistrationInChestnyZnakStatus,
					Order = order,
					Task = task
				};

			var orderTasks = await documentOrderTasks.ToListAsync(cancellationToken);

			return orderTasks;
		}

		public async Task<IList<TimedOutDocFlowGrouppedNode>> GetTimedOutDocFlows(
			IUnitOfWork unitOfWork,
			int timeoutDays,
			CancellationToken cancellationToken)
		{
			var thresholdDate = DateTime.Today.AddDays(-timeoutDays);

			var timedOutDocFlowNodes =
				from task in unitOfWork.Session.Query<DocumentEdoTask>()
				join orderEdoDocument in unitOfWork.Session.Query<OrderEdoDocument>()
					on task.Id equals orderEdoDocument.DocumentTaskId
				join taxcomDocflow in unitOfWork.Session.Query<TaxcomDocflow>()
					on orderEdoDocument.Id equals taxcomDocflow.EdoDocumentId
				join formalEdoRequest in unitOfWork.Session.Query<FormalEdoRequest>()
					on task.FormalEdoRequest.Id equals formalEdoRequest.Id
				join order in unitOfWork.Session.Query<OrderEntity>()
					on formalEdoRequest.Order.Id equals order.Id
				join client in unitOfWork.Session.Query<CounterpartyEntity>()
					on order.Client.Id equals client.Id
				join contract in unitOfWork.Session.Query<CounterpartyContractEntity>()
					on order.Contract.Id equals contract.Id
				join taxcomSettings in unitOfWork.Session.Query<TaxcomEdoSettings>()
					on contract.Organization.Id equals taxcomSettings.OrganizationId
				join organization in unitOfWork.Session.Query<OrganizationEntity>()
					on contract.Organization.Id equals organization.Id
				join edoAccount in unitOfWork.Session.Query<CounterpartyEdoAccountEntity>()
					on new
					{
						ClientId = client.Id,
						OrganizationId = contract.Organization.Id,
						IsDefault = true
					}
					equals new
					{
						ClientId = edoAccount.Counterparty.Id,
						OrganizationId = edoAccount.OrganizationId ?? 0,
						IsDefault = edoAccount.IsDefault
					}
				join wer in unitOfWork.Session.Query<WithdrawalEdoRequest>()
					on order.Id equals wer.Order.Id into withdrawalEdoRequests
				from withdrawalEdoRequest in withdrawalEdoRequests.DefaultIfEmpty()

				let updNum =
					(from docCounter in unitOfWork.Session.Query<DocumentOrganizationCounter>()
					 where docCounter.Order.Id == order.Id
						 && docCounter.Organization.Id == organization.Id
					 orderby docCounter.Id descending
					 select docCounter.DocumentNumber)
					.FirstOrDefault()

				where
					task.Status == EdoTaskStatus.InProgress
					&& taxcomDocflow.CreationTime < thresholdDate && taxcomDocflow.CreationTime >= thresholdDate.AddDays(-1)
					&& (orderEdoDocument.Status == EdoDocumentStatus.Sent
						|| orderEdoDocument.Status == EdoDocumentStatus.InProgress
						&& taxcomDocflow.IsReceived)
					&& orderEdoDocument.AcceptTime == null
					&& order.PaymentType == PaymentType.Cashless
					&& client.PersonType == PersonType.legal
					&& client.ReasonForLeaving == ReasonForLeaving.ForOwnNeeds
					&& edoAccount.ConsentForEdoStatus == ConsentForEdoStatus.Agree
					&& withdrawalEdoRequest == null
					&& !taxcomDocflow.IsReminderToAcceptUpdEmailSent

				select new TimedOutDocFlowRow
				{
					Client = client,
					Organization = organization,
					Order = order,
					TaxcomDocflow = taxcomDocflow,
					OurEdoAccount = taxcomSettings.EdoAccount,
					UpdNum = updNum
				};

			var result = (await timedOutDocFlowNodes.ToListAsync(cancellationToken))
				.GroupBy(x => new { ClientId = x.Client.Id, OrganizationId = x.Organization.Id })
				.Select(g => new TimedOutDocFlowGrouppedNode
				{
					Client = g.First().Client,
					Organization = g.First().Organization,
					Documents = g.Distinct().Select(x => new TimedOutDocFlowDocumentNode
					{
						Order = x.Order,
						TaxcomDocflow = x.TaxcomDocflow,
						OurEdoAccount = x.OurEdoAccount,
						UpdNum = x.UpdNum
					}).ToList()
				})
				.ToList();

			return result;
		}

		public async Task<IList<int>> GetExistingWithdrawalEdoRequestOrders(IUnitOfWork uow, IEnumerable<int> orderIds, CancellationToken cancellationToken)
		{
			var existingOrders = await uow.Session.Query<WithdrawalEdoRequest>()
				.Where(wer => orderIds.Contains(wer.Order.Id))
				.Select(wer => wer.Order.Id)
				.ToListAsync(cancellationToken);
			return existingOrders;
		}

		/// <inheritdoc/>
		public int[] GetWithdrawalTaskIdsForBaseTask(IUnitOfWork uow, int documentTaskId)
		{
			return GetWithdrawalTaskIdsQuery(uow, documentTaskId).ToArray();
		}

		/// <inheritdoc/>
		public TrueMarkDocument[] GetSuccessfulWithdrawalDocumentsForTask(IUnitOfWork uow, int documentTaskId, int orderId)
		{
			// Оба запроса выполняются одним обращением к БД
			var taskDocuments = GetSuccessfulWithdrawalDocumentsOfTaskQuery(uow, documentTaskId).ToFuture();
			var orderDocuments = GetSuccessfulWithdrawalDocumentsOfOrderWithoutTaskQuery(uow, orderId).ToFuture();

			var withdrawalDocuments = taskDocuments.ToArray();

			return withdrawalDocuments.Length > 0
				? withdrawalDocuments
				: orderDocuments.ToArray();
		}

		/// <inheritdoc/>
		public async Task<OrderTaskCancellationSignsNode> GetOrderTaskCancellationSignsAsync(
			IUnitOfWork uow,
			int documentTaskId,
			int orderId,
			CancellationToken cancellationToken)
		{
			// Все запросы выполняются одним обращением к БД
			var acceptedDocumentIdsQuery = uow.Session.Query<OrderEdoDocument>()
				.Where(x => x.DocumentTaskId == documentTaskId && x.AcceptTime != null)
				.Select(x => x.Id)
				.ToFuture();

			var documentIds = uow.Session.Query<OrderEdoDocument>()
				.Where(x => x.DocumentTaskId == documentTaskId)
				.Select(x => x.Id);

			var docflowsQuery = uow.Session.Query<TaxcomDocflow>()
				.Where(x => documentIds.Contains(x.EdoDocumentId) && x.DocflowId != null)
				.Select(x => new DocflowSignNode
				{
					CreationTime = x.CreationTime,
					TrueMarkTraceabilityStatus = x.TrueMarkTraceabilityStatus
				})
				.ToFuture();

			var taskWithdrawalDocumentIdsQuery = GetSuccessfulWithdrawalDocumentsOfTaskQuery(uow, documentTaskId)
				.Select(x => x.Id)
				.ToFuture();

			var orderWithdrawalDocumentIdsQuery = GetSuccessfulWithdrawalDocumentsOfOrderWithoutTaskQuery(uow, orderId)
				.Select(x => x.Id)
				.ToFuture();

			var hasAcceptedDocument = (await acceptedDocumentIdsQuery.GetEnumerableAsync(cancellationToken)).Any();
			var docflows = (await docflowsQuery.GetEnumerableAsync(cancellationToken)).ToList();
			var hasSuccessfulWithdrawal = (await taskWithdrawalDocumentIdsQuery.GetEnumerableAsync(cancellationToken)).Any()
				|| (await orderWithdrawalDocumentIdsQuery.GetEnumerableAsync(cancellationToken)).Any();

			return new OrderTaskCancellationSignsNode
			{
				HasSuccessfulWithdrawal = hasSuccessfulWithdrawal,
				HasAcceptedDocument = hasAcceptedDocument,
				Docflows = docflows
			};
		}

		private static IQueryable<int> GetWithdrawalTaskIdsQuery(IUnitOfWork uow, int documentTaskId) =>
			uow.Session.Query<WithdrawalEdoRequest>()
				.Where(x => x.BaseDocumentEdoTask.Id == documentTaskId && x.Task != null)
				.Select(x => x.Task.Id);

		/// <summary>
		/// Успешные документы вывода из оборота по задачам вывода, созданным для задачи документа
		/// </summary>
		private static IQueryable<TrueMarkDocument> GetSuccessfulWithdrawalDocumentsOfTaskQuery(IUnitOfWork uow, int documentTaskId)
		{
			var withdrawalTaskIds = GetWithdrawalTaskIdsQuery(uow, documentTaskId);

			return uow.Session.Query<TrueMarkDocument>()
				.Where(x => x.WithdrawalEdoTask != null
					&& withdrawalTaskIds.Contains(x.WithdrawalEdoTask.Id)
					&& x.Type == TrueMarkDocument.TrueMarkDocumentType.Withdrawal
					&& x.IsSuccess
					&& x.Guid != null);
		}

		/// <summary>
		/// Успешные документы вывода из оборота по заказу без связи с задачей вывода.
		/// У документов, созданных до добавления связи с задачей вывода, доступна только привязка к заказу
		/// </summary>
		private static IQueryable<TrueMarkDocument> GetSuccessfulWithdrawalDocumentsOfOrderWithoutTaskQuery(IUnitOfWork uow, int orderId) =>
			uow.Session.Query<TrueMarkDocument>()
				.Where(x => x.Order.Id == orderId
					&& x.WithdrawalEdoTask == null
					&& x.Type == TrueMarkDocument.TrueMarkDocumentType.Withdrawal
					&& x.IsSuccess
					&& x.Guid != null);

		public async Task<IList<T>> GetProblemEdoTasks<T>(
			IUnitOfWork uow,
			string problemSourceName,
			DateTime minCreationTime,
			CancellationToken cancellationToken,
			DateTime? maxCreationTime = null
			)
			where T : OrderEdoTask
		{
			EdoTaskProblem edoTaskProblem = null;
			FormalEdoRequest edoRequest = null;
			OrderEdoTask edoTask = null;
			OrderEntity orderAlias = null;

			var tasksIdsQuery = uow.Session.QueryOver(() => edoTaskProblem)
				.JoinAlias(() => edoTaskProblem.EdoTask, () => edoTask)
				.JoinAlias(() => edoTask.FormalEdoRequest, () => edoRequest)
				.JoinAlias(() => edoRequest.Order, () => orderAlias)
				.Where(() => edoTaskProblem.SourceName == problemSourceName)
				.And(() => edoTaskProblem.State == TaskProblemState.Active)
				.And(() => edoTask.CreationTime >= minCreationTime)
				.And(_canProcessOrSendEdo.GetRuleOrderCriterion());

			if(maxCreationTime.HasValue)
			{
				tasksIdsQuery.Where(e => e.CreationTime <= maxCreationTime.Value);
			}
			
			tasksIdsQuery.Select(
				Projections.Distinct(
					Projections.Property(() => edoTask.Id)));
			
			var taskIds = await tasksIdsQuery
				.ListAsync<int>(cancellationToken);

			if(!taskIds.Any())
			{
				return new List<T>();
			}

			var tasks = await uow.Session.Query<T>()
				.Where(t => taskIds.Contains(t.Id))
				.Fetch(t => t.FormalEdoRequest)
				.ThenFetch(r => r.Order)
				.ThenFetch(o => o.Client)
				.ToListAsync(cancellationToken);

			return tasks;
		}

		public async Task<IList<ReceiptContactProblemNode>> GetReceiptContactProblemNodes(
			IUnitOfWork uow,
			IEnumerable<string> problemSourceNames,
			DateTime minCreationTime,
			CancellationToken cancellationToken)
		{
			if(problemSourceNames == null)
			{
				throw new ArgumentNullException(nameof(problemSourceNames));
			}
			
			EdoTaskProblem edoTaskProblem = null;
			FormalEdoRequest edoRequest = null;
			ReceiptEdoTask edoTask = null;
			OrderEntity orderAlias = null;
			EdoTaskProblemRoutineState routineState = null;
			TrueMarkProductCode productCode = null;
			EdoTaskItem edoTaskItem = null;
			ReceiptContactProblemNode result = null;

			var hasCodesSavedToPoolProjection = QueryOver.Of(() => edoTaskItem)
				.JoinAlias(i => i.ProductCode, () => productCode)
				.Where(i => i.CustomerEdoTask.Id == edoTask.Id)
				.And(() => productCode.SourceCodeStatus == SourceProductCodeStatus.SavedToPool)
				.Select(Projections.Conditional(
					Restrictions.IsNull(Projections.Property(() => edoTaskItem.Id)),
					Projections.Constant(false),
					Projections.Constant(true)))
				.Take(1);

			var query = uow.Session.QueryOver(() => edoTaskProblem)
				.JoinAlias(() => edoTaskProblem.EdoTask, () => edoTask)
				.JoinEntityAlias(() => routineState, () => routineState.Problem.Id == edoTaskProblem.Id, JoinType.LeftOuterJoin)
				.JoinAlias(() => edoTask.FormalEdoRequest, () => edoRequest)
				.JoinAlias(() => edoRequest.Order, () => orderAlias)
				.WhereRestrictionOn(() => edoTaskProblem.SourceName).IsInG(problemSourceNames)
				.And(() => edoTaskProblem.State == TaskProblemState.Active)
				.And(() => edoTask.CreationTime >= minCreationTime)
				.And(_canProcessOrSendEdo.GetRuleOrderCriterion())
				.SelectList(list => list
					.Select(Projections.Entity(() => edoTask)).WithAlias(() => result.ReceiptTask)
					.Select(Projections.Entity(() => edoTaskProblem)).WithAlias(() => result.Problem)
					.Select(Projections.Entity(() => routineState)).WithAlias(() => result.RoutineState)
					.Select(() => orderAlias.Id).WithAlias(() => result.OrderId)
					.SelectSubQuery(hasCodesSavedToPoolProjection).WithAlias(() => result.HasCodesSavedToPool)
				)
				.TransformUsing(Transformers.AliasToBean<ReceiptContactProblemNode>())
				;

			return await query.ListAsync<ReceiptContactProblemNode>(cancellationToken);
		}

		public async Task<IList<CodePoolMissingProblemNode>> GetCodePoolMissingProblemNodes(
			IUnitOfWork uow,
			string problemSourceName,
			int? batchSize,
			int retryIntervalHours,
			CancellationToken cancellationToken)
		{
			var retryIntervalHoursAgo = DateTime.UtcNow.AddHours(-retryIntervalHours);

			var query = from problem in uow.Session.Query<ExceptionEdoTaskProblem>()
						join task in uow.Session.Query<OrderEdoTask>()
							on problem.EdoTask.Id equals task.Id
						join request in uow.Session.Query<FormalEdoRequest>()
							on task.FormalEdoRequest.Id equals request.Id
						join order in uow.Session.Query<OrderEntity>()
							on request.Order.Id equals order.Id
						join rs in uow.Session.Query<EdoTaskProblemRoutineState>()
							on problem.Id equals rs.Problem.Id into routineStates
						from rs in routineStates.DefaultIfEmpty()
						where problem.SourceName == problemSourceName
							&& problem.State == TaskProblemState.Active
							&& (rs == null
								|| rs.LastRetryTime == null
								|| rs.LastRetryTime <= retryIntervalHoursAgo)
						orderby (rs == null ? 0 : rs.RetryCount), problem.CreationTime
						select new CodePoolMissingProblemNode
						{
							Problem = problem,
							EdoTask = task,
							RoutineState = rs
						};

			if(batchSize.HasValue)
			{
				query = query.Take(batchSize.Value);
			}

			return await query.ToListAsync(cancellationToken);
		}

		public async Task<IList<TaxcomSendProblemNode>> GetTaxcomSendProblemNodes(
			IUnitOfWork uow,
			string problemSourceName,
			int? batchSize,
			TimeSpan[] retryDelays,
			IEnumerable<EdoTaskStatus> excludedTransferTaskStatuses,
			CancellationToken cancellationToken)
		{
			if(retryDelays == null || retryDelays.Length == 0)
			{
				throw new ArgumentException("Не заданы задержки между попытками", nameof(retryDelays));
			}

			var now = DateTime.Now;
			var retryCount = retryDelays.Length;

			var query = from problem in uow.Session.Query<CustomEdoTaskProblem>()
						join edoTask in uow.Session.Query<EdoTask>()
							on problem.EdoTask.Id equals edoTask.Id
						join orderEdoDocument in uow.Session.Query<OrderEdoDocument>()
							on edoTask.Id equals orderEdoDocument.DocumentTaskId into orderDocuments
						from orderEdoDocument in orderDocuments.DefaultIfEmpty()
						join transferEdoDocument in uow.Session.Query<TransferEdoDocument>()
							on edoTask.Id equals transferEdoDocument.TransferTaskId into transferDocuments
						from transferEdoDocument in transferDocuments.DefaultIfEmpty()
						join routineState in uow.Session.Query<EdoTaskProblemRoutineState>()
							on problem.Id equals routineState.Problem.Id into routineStates
						from routineState in routineStates.DefaultIfEmpty()
						where problem.SourceName == problemSourceName
							&& problem.State == TaskProblemState.Active
							&& (orderEdoDocument != null || transferEdoDocument != null)
							&& (transferEdoDocument == null || !excludedTransferTaskStatuses.Contains(edoTask.Status))
							&& (routineState == null || routineState.RetryCount < retryCount)
						orderby routineState == null ? 0 : routineState.RetryCount, problem.CreationTime
						select new
						{
							Problem = problem,
							EdoTask = edoTask,
							RoutineState = routineState,
							OrderEdoDocument = orderEdoDocument,
							TransferEdoDocument = transferEdoDocument
						};

			if(batchSize.HasValue && batchSize.Value > 0)
			{
				query = query.Take(batchSize.Value);
			}

			var rawResult = await query.ToListAsync(cancellationToken);
			var result = new List<TaxcomSendProblemNode>();
			foreach(var item in rawResult)
			{
				var routineState = item.RoutineState;
				if(routineState?.LastRetryTime != null)
				{
					var retryIndex = Math.Min(routineState.RetryCount, retryDelays.Length - 1);
					var nextRetryTime = routineState.LastRetryTime.Value.Add(retryDelays[retryIndex]);
					if(nextRetryTime > now)
					{
						continue;
					}
				}

				result.Add(new TaxcomSendProblemNode
				{
					Problem = item.Problem,
					EdoTask = item.EdoTask,
					RoutineState = routineState,
					EdoDocument = (OutgoingEdoDocument)item.OrderEdoDocument ?? item.TransferEdoDocument
				});
			}

			if(batchSize.HasValue && batchSize.Value > 0 && result.Count > batchSize.Value)
			{
				result = result.Take(batchSize.Value).ToList();
			}

			return result;
		}

		public async Task<IList<int>> GetSendErrorFiscalDocumentsEdoTasksIds(
			IUnitOfWork uow,
			DateTime minFiscalDocumentCreationTime,
			CancellationToken cancellationToken)
		{
			EdoFiscalDocument fiscalDocument = null;
			ReceiptEdoTask edoTask = null;
			FormalEdoRequest edoRequest = null;
			OrderEntity orderAlias = null;

			var query = uow.Session.QueryOver(() => fiscalDocument)
				.JoinAlias(() => fiscalDocument.ReceiptEdoTask, () => edoTask)
				.JoinAlias(() => edoTask.FormalEdoRequest, () => edoRequest)
				.JoinAlias(() => edoRequest.Order, () => orderAlias)
				.Where(() => fiscalDocument.CreationTime >= minFiscalDocumentCreationTime)
				.And(() => fiscalDocument.Status == FiscalDocumentStatus.SendError)
				.And(() => edoTask.ReceiptStatus == EdoReceiptStatus.Sending)
				.WhereRestrictionOn(() => edoTask.Status).Not.IsIn(EdoTaskStatuses.Inactive)
				.And(_canProcessOrSendEdo.GetRuleOrderCriterion())
				.Select(
					Projections.Distinct(
						Projections.Property(() => edoTask.Id)));

			return await query.ListAsync<int>(cancellationToken);
		}

		public async Task<IList<int>> GetExpiredSendErrorFiscalDocumentsEdoTasksIds(
			IUnitOfWork uow,
			DateTime beforeFiscalDocumentCreationTime,
			CancellationToken cancellationToken)
		{
			EdoFiscalDocument fiscalDocument = null;
			ReceiptEdoTask edoTask = null;
			FormalEdoRequest edoRequest = null;
			OrderEntity orderAlias = null;

			var query = uow.Session.QueryOver(() => fiscalDocument)
				.JoinAlias(() => fiscalDocument.ReceiptEdoTask, () => edoTask)
				.JoinAlias(() => edoTask.FormalEdoRequest, () => edoRequest)
				.JoinAlias(() => edoRequest.Order, () => orderAlias)
				.Where(() => fiscalDocument.CreationTime < beforeFiscalDocumentCreationTime)
				.And(() => fiscalDocument.Status == FiscalDocumentStatus.SendError)
				.And(() => edoTask.ReceiptStatus == EdoReceiptStatus.Sending)
				.WhereRestrictionOn(() => edoTask.Status).Not.IsIn(EdoTaskStatuses.Inactive)
				.And(_canProcessOrSendEdo.GetRuleOrderCriterion())
				.Select(
					Projections.Distinct(
						Projections.Property(() => edoTask.Id)));

			return await query.ListAsync<int>(cancellationToken);
		}

		public async Task<IList<OrderEdoTask>> GetProblemEdoTasks(
			IUnitOfWork uow,
			string problemSourceName,
			DateTime minCreationTime,
			CancellationToken cancellationToken)
		{
			EdoTaskProblem edoTaskProblem = null;
			FormalEdoRequest edoRequest = null;
			OrderEdoTask edoTask = null;
			OrderEntity orderAlias = null;
			
			var query = uow.Session.QueryOver(() => edoTaskProblem)
				.JoinAlias(() => edoTaskProblem.EdoTask, () => edoTask)
				.JoinAlias(() => edoTask.FormalEdoRequest, () => edoRequest)
				.JoinAlias(() => edoRequest.Order, () => orderAlias)
				.Where(() => edoTaskProblem.SourceName == problemSourceName)
				.And(() => edoTaskProblem.State == TaskProblemState.Active)
				.And(() => edoTask.CreationTime >= minCreationTime)
				.And(_canProcessOrSendEdo.GetRuleOrderCriterion())
				.Select(
					Projections.Distinct(
						Projections.Entity(() => edoTask)
						)
					)
				;

			return await query
				.ListAsync<OrderEdoTask>(cancellationToken);
		}

		public async Task<IList<EdoTaskProblemRoutineNode>> GetProblemEdoTasksForResume(
			IUnitOfWork uow,
			string problemSourceName,
			DateTime minCreationTime,
			ReasonForLeaving? reasonForLeaving = null,
			CancellationToken cancellationToken = default)
		{
			ExceptionEdoTaskProblem edoTaskProblem = null;
			EdoTaskProblemDescriptionSourceEntity problemDescription = null;
			FormalEdoRequest edoRequest = null;
			OrderEdoTask edoTask = null;
			OrderEntity orderAlias = null;
			CounterpartyEntity counterparty = null;
			EdoTaskProblemRoutineState routineState = null;
			EdoTaskProblemRoutineNode result = null;

			var query = uow.Session.QueryOver(() => edoTaskProblem)
				.JoinEntityAlias(() => problemDescription, () => edoTaskProblem.SourceName == problemDescription.Name)
				.JoinAlias(() => edoTaskProblem.EdoTask, () => edoTask)
				.JoinAlias(() => edoTask.FormalEdoRequest, () => edoRequest)
				.JoinAlias(() => edoRequest.Order, () => orderAlias)
				.JoinAlias(() => orderAlias.Client, () => counterparty)
				.JoinEntityAlias(() => routineState, () => routineState.Problem.Id == edoTaskProblem.Id, JoinType.LeftOuterJoin)
				.Where(() => edoTaskProblem.SourceName == problemSourceName)
				.And(() => edoTaskProblem.State == TaskProblemState.Active)
				.And(() => edoTask.CreationTime >= minCreationTime)
				.And(_canProcessOrSendEdo.GetRuleOrderCriterion())
				.And(
					Restrictions.Or(
						Restrictions.IsNull(Projections.Property(() => routineState.Id)),
						Restrictions.Where(() => routineState.RetryCount <= 1)));

			if(reasonForLeaving.HasValue)
			{
				query.And(() => counterparty.ReasonForLeaving == reasonForLeaving);
			}
			
			query.SelectList(list => list
					.Select(Projections.Entity(() => edoTask)).WithAlias(() => result.EdoTask)
					.Select(Projections.Entity(() => edoTaskProblem)).WithAlias(() => result.Problem)
					.Select(() => problemDescription.Description).WithAlias(() => result.ProblemDescription)
					.Select(() => problemDescription.Recommendation).WithAlias(() => result.Recommendation)
					.Select(Projections.Entity(() => routineState)).WithAlias(() => result.RoutineState)
					.Select(() => orderAlias.Id).WithAlias(() => result.OrderId)
					.Select(() => edoTaskProblem.ExceptionMessage).WithAlias(() => result.ExceptionMessage)
				)
				.TransformUsing(Transformers.AliasToBean<EdoTaskProblemRoutineNode>())
				;

			return await query
				.ListAsync<EdoTaskProblemRoutineNode>(cancellationToken);
		}

		public IEnumerable<EdoInOrderDocumentNode> GetEdoInOrderDocuments(IUnitOfWork uow, int orderId)
		{
			var stopwatch = Stopwatch.StartNew();
			var sql = @"
select
	ecr.`time` as :request_time,
	ecr.id as :request_id,
	ecr.source as :request_source,
	(select GET_PERSON_NAME_WITH_INITIALS(e.last_name, e.name, e.patronymic) from employees e where e.id = ecr.author_id) as :manual_request_author,
	null as :request_type,
	null as :order_document_id,
	null as :order_document_type,
	et.id as :task_id,
	et.`type` as :task_type,
	et.document_type as :formal_document_type,
	et.status as :task_status,
	document_task_stage as :task_upd_stage,
	receipt_status as :task_receipt_stage,
	tender_task_stage as :task_tender_stage,
	(select count(*) from true_mark_product_codes tmpc where tmpc.customer_request_id = ecr.id) as :codes_count_in_request,
	(select count(*) from true_mark_product_codes tmpc 
		left join edo_order_task_items eoti on eoti.product_code_id = tmpc.id
		where eoti.order_edo_task_id = et.id) as :codes_used_in_task,
	et.cancellation_reason as :cancellation_reason,
	eod.id as :edo_document_id,
	eod.status as :edo_document_status,
	eod.discrepancy_state as :docflow_discrepancy_state,
	null as :pdf_file_key
from edo_customer_requests ecr
left join edo_tasks et on et.id = ecr.order_task_id
left join edo_outgoing_documents eod on eod.document_task_id = et.id
where ecr.order_id = :order_id
	and et.`type` in ('Document', 'Receipt', 'Tender', 'InformalOrderDocument', 'SaveCode', 'Withdrawal')
union all
select
	eir.`time` as :request_time,
	eir.id as :request_id,
	eir.source as :request_source,
	(select GET_PERSON_NAME_WITH_INITIALS(e.last_name, e.name, e.patronymic) from employees e
		where e.id = coalesce(eir.author_id, (select o.author_employee_id from orders o
			where o.id = eir.order_id and eir.source = 'None'
				and od.type in ('Bill', 'SpecialBill')))) as :manual_request_author,
	eir.document_type as :request_type,
	eir.order_document_id as :order_document_id,
	od.type as :order_document_type,
	et.id as :task_id,
	coalesce(et.`type`, 'InformalOrderDocument') as :task_type,
	et.document_type as :formal_document_type,
	coalesce(et.status, 'Waiting') as :task_status,
	null as :task_upd_stage,
	null as :task_receipt_stage,
	null as :task_tender_stage,
	null as :codes_count_in_request,
	null as :codes_used_in_task,
	et.cancellation_reason as :cancellation_reason,
	eod.id as :edo_document_id,
	eod.status as :edo_document_status,
	eod.discrepancy_state as :docflow_discrepancy_state,
	eod.pdf_file_key as :pdf_file_key
from edo_informal_requests eir
left join order_documents od on od.id = eir.order_document_id
left join edo_tasks et on et.id = eir.order_document_task_id
left join edo_outgoing_documents eod on eod.informal_document_task_id = et.id
where eir.order_id = :order_id
	and (et.`type` in ('Document', 'Receipt', 'Tender', 'InformalOrderDocument', 'SaveCode', 'Withdrawal')
		or et.id is null)
;
";

			var query = uow.Session.CreateSQLQuery(sql)
				.MapParametersToNode<EdoInOrderDocumentNode>()
				.Map("request_time", x => x.RequestTime, NHibernateUtil.DateTime)
				.Map("request_id", x => x.RequestId, NHibernateUtil.Int32)
				.Map("request_source", x => x.RequestSource, new EnumStringType<EdoRequestSource>())
				.Map("manual_request_author", x => x.ManualRequestAuthor, NHibernateUtil.String)
				.Map("request_type", x => x.RequestType, new EnumStringType<InformalEdoRequestType>())
				.Map("order_document_id", x => x.OrderDocumentId, NHibernateUtil.Int32)
				.Map("order_document_type", x => x.InformalOrderDocumentType, new EnumStringType<OrderDocumentType>())
				.Map("pdf_file_key", x => x.PdfFileKey, NHibernateUtil.String)
				.Map("task_id", x => x.TaskId, NHibernateUtil.Int32)
				.Map("task_type", x => x.TaskType, new EnumStringType<EdoTaskType>())
				.Map("formal_document_type", x => x.FormalDocumentType, new EnumStringType<EdoDocumentType>())
				.Map("task_status", x => x.TaskStatus, new EnumStringType<EdoTaskStatus>())
				.Map("task_upd_stage", x => x.TaskUpdStage, new EnumStringType<DocumentEdoTaskStage>())
				.Map("task_receipt_stage", x => x.TaskReceiptStage, new EnumStringType<EdoReceiptStatus>())
				.Map("task_tender_stage", x => x.TaskTenderStage, new EnumStringType<TenderEdoTaskStage>())
				.Map("codes_count_in_request", x => x.CodesInRequest, NHibernateUtil.Int32)
				.Map("codes_used_in_task", x => x.CodesUsedInTask, NHibernateUtil.Int32)
				.Map("cancellation_reason", x => x.CancellationReason, NHibernateUtil.String)
				.Map("edo_document_id", x => x.DocumentId, NHibernateUtil.Int32)
				.Map("edo_document_status", x => x.EdoDocumentStatus, new EnumStringType<EdoDocumentStatus>())
				.Map("docflow_discrepancy_state", x => x.DocflowDiscrepancyState, new EnumStringType<EdoDiscrepancyState>())
				.SetResultTransformer();

			query.SetParameter("order_id", orderId);
			var result = query.List<EdoInOrderDocumentNode>();
			_logger.Info(
				"ЭДО заказа {OrderId}: EdoRepository.GetEdoInOrderDocuments, строк {Count}: {Elapsed}",
				orderId,
				result.Count,
				stopwatch.Elapsed);

			return result;
		}

		public IEnumerable<EdoInOrderProblemNode> GetEdoProblemsForOrder(IUnitOfWork uow, int orderId)
		{
			var totalStopwatch = Stopwatch.StartNew();
			var stepStopwatch = Stopwatch.StartNew();
			OrderEdoTask orderEdoTaskAlias = null;
			FormalEdoRequest edoRequestAlias = null;
			InformalEdoRequest informalEdoRequestAlias = null;
			EdoTaskProblem edoTaskProblemAlias = null;
			EdoTaskProblemCustomSourceEntity customProblemDescriptionSourceAlias = null;
			EdoTaskProblemValidatorSourceEntity validatorDescriptionSourceAlias = null;
			EdoTaskProblemExceptionSourceEntity exceptionDescriptionSourceAlias = null;
			CustomEdoTaskProblem customProblemAlias = null;
			TransferEdoRequestIteration transferIterationAlias = null;
			TransferEdoRequest transferRequestAlias = null;
			TransferEdoTask transferEdoTaskAlias = null;
			EdoInOrderProblemNode resultAlias = null;

			var edoTasksProblems = uow.Session.QueryOver(() => edoTaskProblemAlias)
				.Left.JoinAlias(() => edoTaskProblemAlias.EdoTask, () => orderEdoTaskAlias)
				.Left.JoinAlias(() => orderEdoTaskAlias.FormalEdoRequest, () => edoRequestAlias)
				.JoinEntityAlias(
					() => informalEdoRequestAlias,
					() => informalEdoRequestAlias.Task.Id == orderEdoTaskAlias.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => customProblemDescriptionSourceAlias,
					() => customProblemDescriptionSourceAlias.Name == edoTaskProblemAlias.SourceName,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => validatorDescriptionSourceAlias,
					() => validatorDescriptionSourceAlias.Name == edoTaskProblemAlias.SourceName,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => exceptionDescriptionSourceAlias,
					() => exceptionDescriptionSourceAlias.Name == edoTaskProblemAlias.SourceName,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => customProblemAlias,
					() => customProblemAlias.Id == edoTaskProblemAlias.Id,
					JoinType.LeftOuterJoin
				)
				.Where(() => edoRequestAlias.Order.Id == orderId || informalEdoRequestAlias.Order.Id == orderId)
				.SelectList(list => list
					.SelectGroup(() => edoTaskProblemAlias.Id).WithAlias(() => resultAlias.TaskProblemId)
					.Select(() => orderEdoTaskAlias.Id).WithAlias(() => resultAlias.OrderTaskId)
					.Select(() => edoTaskProblemAlias.CreationTime).WithAlias(() => resultAlias.Time)
					.Select(() => edoTaskProblemAlias.State).WithAlias(() => resultAlias.State)

					.Select(
						Projections.Conditional(
							Restrictions.IsNotNull(
								Projections.Property(() => exceptionDescriptionSourceAlias.Name)
							),
							Projections.Constant("Исключение"),
							Projections.SqlFunction(
								"coalesce",
								NHibernateUtil.String,
								Projections.Property(() => customProblemDescriptionSourceAlias.Message),
								Projections.Property(() => validatorDescriptionSourceAlias.Message)
							)
						)
					).WithAlias(() => resultAlias.Message)
					.Select(() => customProblemAlias.CustomMessage).WithAlias(() => resultAlias.CustomMessage)

					.Select(
						Projections.SqlFunction(
							"coalesce",
							NHibernateUtil.String,
							Projections.Property(() => customProblemDescriptionSourceAlias.Description),
							Projections.Property(() => validatorDescriptionSourceAlias.Description),
							Projections.Property(() => exceptionDescriptionSourceAlias.Description)
						)
					).WithAlias(() => resultAlias.Description)

					.Select(
						Projections.SqlFunction(
							"coalesce",
							NHibernateUtil.String,
							Projections.Property(() => customProblemDescriptionSourceAlias.Recommendation),
							Projections.Property(() => validatorDescriptionSourceAlias.Recommendation),
							Projections.Property(() => exceptionDescriptionSourceAlias.Recommendation)
						)
					).WithAlias(() => resultAlias.Recommendation)
				)
				.TransformUsing(Transformers.AliasToBean<EdoInOrderProblemNode>())
				.List<EdoInOrderProblemNode>();
			_logger.Info(
				"ЭДО заказа {OrderId}: загрузка проблем основных ЭДО-задач, строк {Count}: {Elapsed}",
				orderId,
				edoTasksProblems.Count,
				stepStopwatch.Elapsed);


			stepStopwatch.Restart();
			var edoTransferTasksProblems = uow.Session.QueryOver(() => edoTaskProblemAlias)
				.Left.JoinAlias(() => edoTaskProblemAlias.EdoTask, () => transferEdoTaskAlias)
				.JoinEntityAlias(
					() => transferRequestAlias,
					() => transferEdoTaskAlias.Id == transferRequestAlias.TransferEdoTask.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => transferIterationAlias,
					() => transferIterationAlias.Id == transferRequestAlias.Iteration.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => orderEdoTaskAlias,
					() => orderEdoTaskAlias.Id == transferIterationAlias.OrderEdoTask.Id,
					JoinType.LeftOuterJoin
				)
				.Left.JoinAlias(() => orderEdoTaskAlias.FormalEdoRequest, () => edoRequestAlias)
				.JoinEntityAlias(
					() => customProblemDescriptionSourceAlias,
					() => customProblemDescriptionSourceAlias.Name == edoTaskProblemAlias.SourceName,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => validatorDescriptionSourceAlias,
					() => validatorDescriptionSourceAlias.Name == edoTaskProblemAlias.SourceName,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => exceptionDescriptionSourceAlias,
					() => exceptionDescriptionSourceAlias.Name == edoTaskProblemAlias.SourceName,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => customProblemAlias,
					() => customProblemAlias.Id == edoTaskProblemAlias.Id,
					JoinType.LeftOuterJoin
				)
				.Where(() => edoRequestAlias.Order.Id == orderId)
				.SelectList(list => list
					.SelectGroup(() => edoTaskProblemAlias.Id).WithAlias(() => resultAlias.TaskProblemId)
					.Select(() => transferEdoTaskAlias.Id).WithAlias(() => resultAlias.TransferTaskId)
					.Select(() => edoTaskProblemAlias.CreationTime).WithAlias(() => resultAlias.Time)
					.Select(() => edoTaskProblemAlias.State).WithAlias(() => resultAlias.State)

					.Select(
						Projections.Conditional(
							Restrictions.IsNotNull(
								Projections.Property(() => exceptionDescriptionSourceAlias.Name)
							),
							Projections.Constant("Исключение"),
							Projections.SqlFunction(
								"coalesce",
								NHibernateUtil.String,
								Projections.Property(() => customProblemDescriptionSourceAlias.Message),
								Projections.Property(() => validatorDescriptionSourceAlias.Message)
							)
						)
					).WithAlias(() => resultAlias.Message)
					.Select(() => customProblemAlias.CustomMessage).WithAlias(() => resultAlias.CustomMessage)

					.Select(
						Projections.SqlFunction(
							"coalesce",
							NHibernateUtil.String,
							Projections.Property(() => customProblemDescriptionSourceAlias.Description),
							Projections.Property(() => validatorDescriptionSourceAlias.Description),
							Projections.Property(() => exceptionDescriptionSourceAlias.Description)
						)
					).WithAlias(() => resultAlias.Description)

					.Select(
						Projections.SqlFunction(
							"coalesce",
							NHibernateUtil.String,
							Projections.Property(() => customProblemDescriptionSourceAlias.Recommendation),
							Projections.Property(() => validatorDescriptionSourceAlias.Recommendation),
							Projections.Property(() => exceptionDescriptionSourceAlias.Recommendation)
						)
					).WithAlias(() => resultAlias.Recommendation)
				)
				.TransformUsing(Transformers.AliasToBean<EdoInOrderProblemNode>())
				.List<EdoInOrderProblemNode>();
			_logger.Info(
				"ЭДО заказа {OrderId}: загрузка проблем трансферных ЭДО-задач, строк {Count}: {Elapsed}",
				orderId,
				edoTransferTasksProblems.Count,
				stepStopwatch.Elapsed);

			var allProblems = edoTasksProblems
				.Union(edoTransferTasksProblems)
				.GroupBy(x => x.TaskProblemId)
				.ToDictionary(x => x.Key, x => x.First())
				;

			var problemIds = allProblems.Keys.ToList();
			if(!problemIds.Any())
			{
				_logger.Info(
					"ЭДО заказа {OrderId}: GetEdoProblemsForOrder без элементов проблем, всего {Count}: {Elapsed}",
					orderId,
					allProblems.Count,
					totalStopwatch.Elapsed);
				return allProblems.Values;
			}

			var sql = @"
select
	etpi.edo_task_problem_id as problem_id,
	IFNULL(result_tmic.raw_code, source_tmic.raw_code) as problem_item
from edo_task_problem_items etpi 
left join edo_order_task_items eoti on eoti.id = etpi.order_edo_task_item_id  
left join true_mark_product_codes tmpc on tmpc.id = eoti.product_code_id
left join true_mark_identification_code source_tmic on source_tmic.id = tmpc.source_code_id
left join true_mark_identification_code result_tmic on result_tmic.id = tmpc.result_code_id
where etpi.edo_task_problem_id in (:problem_ids)
group by etpi.id
union all
select
	etpci.edo_task_problem_id as problem_id,
	CAST(etpci.gtin_id AS CHAR) as problem_item
from edo_task_problem_custom_items etpci
where etpci.`type` = 'Gtin'
and etpci.edo_task_problem_id in (:problem_ids)
; 
";

			var query = uow.Session.CreateSQLQuery(sql)
				.AddScalar("problem_id", NHibernateUtil.Int32)
				.AddScalar("problem_item", NHibernateUtil.String)
				.SetParameterList("problem_ids", problemIds);
			stepStopwatch.Restart();
			var problemItems = query.List<object[]>()
				.Select(x => new
				{
					ProblemId = (int)x[0],
					ProblemItem = (string)x[1]
				});
			_logger.Info(
				"ЭДО заказа {OrderId}: загрузка элементов проблем, problemIds {ProblemIdsCount}: {Elapsed}",
				orderId,
				problemIds.Count,
				stepStopwatch.Elapsed);

			;
			foreach(var problemItemsGroup in problemItems.GroupBy(x => x.ProblemId))
			{
				if(allProblems.TryGetValue(problemItemsGroup.Key, out EdoInOrderProblemNode problem))
				{
					problem.ProblemItems = problemItemsGroup.Select(x => x.ProblemItem);
				}
			}

			_logger.Info(
				"ЭДО заказа {OrderId}: GetEdoProblemsForOrder всего проблем {Count}: {Elapsed}",
				orderId,
				allProblems.Count,
				totalStopwatch.Elapsed);
			return allProblems.Values;
		}

		public IEnumerable<EdoInOrderTransferNode> GetTransferEdoTasksForOrder(IUnitOfWork uow, int orderId)
		{
			var totalStopwatch = Stopwatch.StartNew();
			var stepStopwatch = Stopwatch.StartNew();
			OrderEdoTask orderEdoTaskAlias = null;
			FormalEdoRequest edoRequestAlias = null;
			TransferEdoRequestIteration transferIterationAlias = null;
			TransferEdoRequest transferRequestAlias = null;
			TransferEdoTask transferEdoTaskAlias = null;
			OrganizationEntity organizationFromAlias = null;
			OrganizationEntity organizationToAlias = null;
			EdoInOrderTransferNode resultAlias = null;

			var transferTasks = uow.Session.QueryOver(() => transferEdoTaskAlias)
				.JoinEntityAlias(
					() => transferRequestAlias,
					() => transferEdoTaskAlias.Id == transferRequestAlias.TransferEdoTask.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => transferIterationAlias,
					() => transferIterationAlias.Id == transferRequestAlias.Iteration.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => orderEdoTaskAlias,
					() => orderEdoTaskAlias.Id == transferIterationAlias.OrderEdoTask.Id,
					JoinType.LeftOuterJoin
				)
				.Left.JoinAlias(() => orderEdoTaskAlias.FormalEdoRequest, () => edoRequestAlias)
				.JoinEntityAlias(
					() => organizationFromAlias,
					() => organizationFromAlias.Id == transferRequestAlias.FromOrganizationId,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => organizationToAlias,
					() => organizationToAlias.Id == transferRequestAlias.ToOrganizationId,
					JoinType.LeftOuterJoin
				)
				.Where(() => edoRequestAlias.Order.Id == orderId)
				.SelectList(list => list
					.SelectGroup(() => transferEdoTaskAlias.Id).WithAlias(() => resultAlias.TransferTaskId)
					.Select(() => orderEdoTaskAlias.Id).WithAlias(() => resultAlias.OrderTaskId)
					.Select(() => transferIterationAlias.Id).WithAlias(() => resultAlias.RequestIterationId)
					.Select(() => transferRequestAlias.Id).WithAlias(() => resultAlias.RequestId)
					.Select(() => transferIterationAlias.Time).WithAlias(() => resultAlias.RequestTime)
					.Select(() => transferIterationAlias.Status).WithAlias(() => resultAlias.RequestIterationStatus)
					.Select(() => organizationFromAlias.Id).WithAlias(() => resultAlias.OrganizationFromId)
					.Select(() => organizationFromAlias.Name).WithAlias(() => resultAlias.OrganizationFrom)
					.Select(() => organizationToAlias.Id).WithAlias(() => resultAlias.OrganizationToId)
					.Select(() => organizationToAlias.Name).WithAlias(() => resultAlias.OrganizationTo)
					.Select(() => transferEdoTaskAlias.Status).WithAlias(() => resultAlias.Status)
					.Select(() => transferEdoTaskAlias.TransferStatus).WithAlias(() => resultAlias.TransferStage)
				)
				.TransformUsing(Transformers.AliasToBean<EdoInOrderTransferNode>())
				.List<EdoInOrderTransferNode>()
			;
			_logger.Info(
				"ЭДО заказа {OrderId}: загрузка трансферных задач, строк {Count}: {Elapsed}",
				orderId,
				transferTasks.Count,
				stepStopwatch.Elapsed);

			var transferRequestIds = transferTasks.Select(x => x.RequestId);
			if(!transferRequestIds.Any())
			{
				_logger.Info(
					"ЭДО заказа {OrderId}: GetTransferEdoTasksForOrder без кодов, всего {Count}: {Elapsed}",
					orderId,
					transferTasks.Count,
					totalStopwatch.Elapsed);
				return transferTasks;
			}

			var sql = @"
select
	eti.transfer_edo_request_id as request_id,
	REPLACE(IFNULL(result_tmic.raw_code, source_tmic.raw_code), '\\u001d', '') as transfered_code
from edo_transfered_items eti 
left join edo_order_task_items eoti on eoti.id = eti.order_edo_task_item_id  
left join true_mark_product_codes tmpc on tmpc.id = eoti.product_code_id
left join true_mark_identification_code source_tmic on source_tmic.id = tmpc.source_code_id
left join true_mark_identification_code result_tmic on result_tmic.id = tmpc.result_code_id
where eti.transfer_edo_request_id in (:request_ids)
; 
";

			var query = uow.Session.CreateSQLQuery(sql)
				.AddScalar("request_id", NHibernateUtil.Int32)
				.AddScalar("transfered_code", NHibernateUtil.String)
				.SetParameterList("request_ids", transferRequestIds);
			stepStopwatch.Restart();
			var transferedCodes = query.List<object[]>()
				.Select(x => new
				{
					RequestId = (int)x[0],
					TransferedCode = (string)x[1]
				});
			_logger.Info(
				"ЭДО заказа {OrderId}: загрузка кодов трансферных задач: {Elapsed}",
				orderId,
				stepStopwatch.Elapsed);

			var codesDic = transferedCodes
				.GroupBy(x => x.RequestId)
				.ToDictionary(x => x.Key, x => x.Select(g => g.TransferedCode));
			foreach(var transferTask in transferTasks)
			{
				if(codesDic.TryGetValue(transferTask.RequestId, out IEnumerable<string> codes))
				{
					transferTask.TransferedCodes = codes.ToList();
				}
			}

			_logger.Info(
				"ЭДО заказа {OrderId}: GetTransferEdoTasksForOrder всего задач {Count}: {Elapsed}",
				orderId,
				transferTasks.Count,
				totalStopwatch.Elapsed);
			return transferTasks;
		}

		public IEnumerable<EdoInOrderReceiptNode> GetReceiptsForOrder(IUnitOfWork uow, int orderId)
		{
			EdoFiscalDocument edoFiscalDocumentAlias = null;
			ReceiptEdoTask receiptEdoTaskAlias = null;
			FormalEdoRequest formalEdoRequestAlias = null;
			FiscalMoneyPosition fiscalMoneyPositionAlias = null;
			EdoInOrderReceiptNode resultAlias = null;

			var result = uow.Session.QueryOver(() => edoFiscalDocumentAlias)
				.Left.JoinAlias(() => edoFiscalDocumentAlias.ReceiptEdoTask, () => receiptEdoTaskAlias)
				.JoinEntityAlias(
					() => formalEdoRequestAlias,
					() => formalEdoRequestAlias.Task.Id == receiptEdoTaskAlias.Id,
					JoinType.LeftOuterJoin
				)
				.Left.JoinAlias(() => edoFiscalDocumentAlias.MoneyPositions, () => fiscalMoneyPositionAlias)
				.Where(() => formalEdoRequestAlias.Order.Id == orderId)
				.SelectList(list => list
					.SelectGroup(() => edoFiscalDocumentAlias.Id).WithAlias(() => resultAlias.FiscalDocumentId)
					.Select(() => receiptEdoTaskAlias.Id).WithAlias(() => resultAlias.OrderEdoTaskId)
					.Select(() => edoFiscalDocumentAlias.DocumentGuid).WithAlias(() => resultAlias.DocumentGuid)
					.Select(() => edoFiscalDocumentAlias.DocumentNumber).WithAlias(() => resultAlias.DocumentNumber)
					.Select(() => edoFiscalDocumentAlias.DocumentType).WithAlias(() => resultAlias.DocumentType)
					.Select(() => edoFiscalDocumentAlias.CreationTime).WithAlias(() => resultAlias.CreationTime)
					.Select(() => edoFiscalDocumentAlias.Status).WithAlias(() => resultAlias.DocumentStatus)
					.Select(() => edoFiscalDocumentAlias.Index).WithAlias(() => resultAlias.Index)
					.Select(() => edoFiscalDocumentAlias.Contact).WithAlias(() => resultAlias.Contact)
					.Select(() => edoFiscalDocumentAlias.FiscalNumber).WithAlias(() => resultAlias.FiscalNumber)
					.Select(() => edoFiscalDocumentAlias.FiscalMark).WithAlias(() => resultAlias.FiscalMark)
					.Select(() => edoFiscalDocumentAlias.FiscalKktNumber).WithAlias(() => resultAlias.FiscalKktNumber)
					.Select(() => edoFiscalDocumentAlias.FiscalTime).WithAlias(() => resultAlias.FiscalTime)
					.Select(() => edoFiscalDocumentAlias.CashierName).WithAlias(() => resultAlias.Cashier)
					.Select(() => edoFiscalDocumentAlias.ClientInn).WithAlias(() => resultAlias.ClientInn)
					.Select(() => edoFiscalDocumentAlias.FailureMessage).WithAlias(() => resultAlias.FailureMessage)
					.SelectSum(() => fiscalMoneyPositionAlias.Sum).WithAlias(() => resultAlias.Sum)
				)
				.TransformUsing(Transformers.AliasToBean<EdoInOrderReceiptNode>())
				.List<EdoInOrderReceiptNode>();
			return result;
		}
		
		public IEnumerable<EdoInOrderTaxcomDocflowNode> GetEdoInOrderDocflows(IUnitOfWork uow, int orderId)
		{
			var stopwatch = Stopwatch.StartNew();
			var sql = @"
select
	eod.id as :docflow_id,
	eod.document_task_id as :task_id,
	eod.creation_time as :docflow_creation_time,
	eod.status as :docflow_status,
	td.creation_time as :taxcom_docflow_send_time,
	td.docflow_id as :taxcom_docflow_id,
	td.`state_change_time` as :last_taxcom_status_update,
	td.`state` as :taxcom_status,
	td.`true_mark_traceability_status` as :taxcom_true_mark_traceability_status,
	td.`error_message` as :taxcom_error_message
from edo_outgoing_documents eod
left join edo_customer_requests ecr on ecr.order_task_id = eod.document_task_id
left join taxcom_docflows td on td.edo_document_id = eod.id
where ecr.order_id = :order_id
union all
select
	eod.id as :docflow_id,
	eod.transfer_task_id as :task_id,
	eod.creation_time as :docflow_creation_time,
	eod.status as :docflow_status,
	td.creation_time as :taxcom_docflow_send_time,
	td.docflow_id as :taxcom_docflow_id,
	td.`state_change_time` as :last_taxcom_status_update,
	td.`state` as :taxcom_status,
	td.`true_mark_traceability_status` as :taxcom_true_mark_traceability_status,
	td.`error_message` as :taxcom_error_message
from edo_outgoing_documents eod
left join edo_transfer_requests etr on etr.transfer_edo_task_id = eod.transfer_task_id 
left join edo_transfer_request_iterations etri on etri.id = etr.iteration_id 
left join edo_customer_requests ecr on ecr.order_task_id = etri.order_edo_task_id
left join taxcom_docflows td on td.edo_document_id = eod.id
where ecr.order_id = :order_id
;
";

			var query = uow.Session.CreateSQLQuery(sql)
				.MapParametersToNode<EdoInOrderTaxcomDocflowNode>()
				.Map("docflow_id", x => x.DocflowId, NHibernateUtil.Int32)
				.Map("task_id", x => x.TaskId, NHibernateUtil.Int32)
				.Map("docflow_creation_time", x => x.DocflowCreationTime, NHibernateUtil.DateTime)
				.Map("docflow_status", x => x.DocflowStatus, new EnumStringType<EdoDocumentStatus>())
				.Map("taxcom_docflow_send_time", x => x.TaxcomDocflowSendTime, NHibernateUtil.DateTime)
				.Map("taxcom_docflow_id", x => x.TaxcomDocflowId, NHibernateUtil.Guid)
				.Map("last_taxcom_status_update", x => x.LastTaxcomStatusUpdateTime, NHibernateUtil.DateTime)
				.Map("taxcom_status", x => x.TaxcomStatus, new EnumStringType<EdoDocFlowStatus>())
				.Map("taxcom_true_mark_traceability_status", x => x.TaxcomTraceabilityStatus, new EnumStringType<TrueMarkTraceabilityStatus>())
				.Map("taxcom_error_message", x => x.TaxcomErrorMessage, NHibernateUtil.String)
				.SetResultTransformer();

			query.SetParameter("order_id", orderId);
			var result = query.List<EdoInOrderTaxcomDocflowNode>();

			_logger.Info(
				"ЭДО заказа {OrderId}: EdoRepository.GetEdoInOrderDocflows, строк {Count}: {Elapsed}",
				orderId,
				result.Count,
				stopwatch.Elapsed
			);

			return result;
		}

		public async Task<OrderEdoTask> GetOrderEdoTaskById(
			IUnitOfWork uow,
			int taskId,
			CancellationToken cancellationToken = default)
		{
			var task = await uow.Session.Query<OrderEdoTask>()
				.Fetch(t => t.FormalEdoRequest)
				.ThenFetch(r => r.Order)
				.FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken);

			return task;
		}

		public EdoDocFlowStatus[] GetRecievedEdoDocFlowStatuses()
		{
			return new EdoDocFlowStatus[]
				{
					EdoDocFlowStatus.Sent,
					EdoDocFlowStatus.Succeed,
					EdoDocFlowStatus.Warning,
					EdoDocFlowStatus.Cancelled,
					EdoDocFlowStatus.WaitingForCancellation,
					EdoDocFlowStatus.CompletedWithDivergences,
					EdoDocFlowStatus.NotAccepted
				};
		}

		public EdoDocumentStatus[] GetInProgressOrCompletedStatuses()
		{
			return new EdoDocumentStatus[]
				{
					EdoDocumentStatus.InProgress,
					EdoDocumentStatus.Sent,
					EdoDocumentStatus.Succeed,
					EdoDocumentStatus.CompletedWithDivergences
				};
		}

		public async Task<IList<OrderEdoTask>> GetStaleNewEdoTasks(
			IUnitOfWork uow,
			DateTime maxCreationTime,
			int batchSize,
			CancellationToken cancellationToken = default)
		{
			var documentTasks = await GetStaleNewEdoTasks<DocumentEdoTask>(
				uow,
				x => x.Stage == DocumentEdoTaskStage.New && x.DocumentType == EdoDocumentType.UPD,
				maxCreationTime,
				batchSize,
				cancellationToken);

			var receiptTasks = await GetStaleNewEdoTasks<ReceiptEdoTask>(
				uow,
				x => x.ReceiptStatus == EdoReceiptStatus.New,
				maxCreationTime,
				batchSize,
				cancellationToken);

			var tenderTasks = await GetStaleNewEdoTasks<TenderEdoTask>(
				uow,
				x => x.Stage == TenderEdoTaskStage.New,
				maxCreationTime,
				batchSize,
				cancellationToken);

			var saveCodesTasks = await GetStaleNewEdoTasks<SaveCodesEdoTask>(
				uow,
				x => true,
				maxCreationTime,
				batchSize,
				cancellationToken);

			return documentTasks
				.Cast<OrderEdoTask>()
				.Concat(receiptTasks)
				.Concat(tenderTasks)
				.Concat(saveCodesTasks)
				.OrderBy(x => x.CreationTime)
				.Take(batchSize)
				.ToList();
		}

		private Task<List<TTask>> GetStaleNewEdoTasks<TTask>(
			IUnitOfWork uow,
			Expression<Func<TTask, bool>> initialStagePredicate,
			DateTime maxCreationTime,
			int batchSize,
			CancellationToken cancellationToken)
			where TTask : OrderEdoTask
		{
			var taskIdsWithRetriedDeviations = uow.Session.Query<EdoTaskDeviation>()
				.Where(x => x.State == TaskProblemState.Active && x.RetryTime != null && x.EdoTask != null)
				.Select(x => x.EdoTask.Id);

			return uow.Session.Query<TTask>()
				.Where(x => x.Status == EdoTaskStatus.New && x.CreationTime <= maxCreationTime)
				.Where(initialStagePredicate)
				.Where(x => !taskIdsWithRetriedDeviations.Contains(x.Id))
				.Where(_canProcessOrSendEdo.GetRuleExpression<TTask>())
				.OrderBy(x => x.CreationTime)
				.Take(batchSize)
				.ToListAsync(cancellationToken);
		}

		public bool HasActiveProblemWithSource(IUnitOfWork uow, int taskId, IEnumerable<string> sourceNames)
		{
			return uow.GetAll<EdoTaskProblem>()
				.Any(x => 
					x.EdoTask.Id == taskId
					&& x.State == TaskProblemState.Active
					&& sourceNames.Contains(x.SourceName));
		}

		public EdoDiscrepancyNode GetEdoDiscrepancy(IUnitOfWork uow, int edoDocumentId)
		{
			var sql = $@"
select
	o.id as :order_id,
	o.delivery_date as :delivery_date,
	o.order_status as :order_status,
	et.id as :order_task_id,
	eod.id as :edo_document_id,
	eod.creation_time as :edo_document_time,
	eod.status as :document_status,
	td.docflow_id as :taxcom_docflow_id,
	td.state as :taxcom_docflow_status,
	td.state_change_time as :taxcom_status_time,
	td.cancellation_offer_message as :cancellation_offer_message,
	td.correction_notice_message  as :correction_notice_message,
	td.discrepancy_message as :discrepancy_message
from edo_outgoing_documents eod
left join edo_tasks et on et.id = eod.document_task_id
left join edo_customer_requests ecr on ecr.order_task_id = et.id
left join orders o on o.id = ecr.order_id
left join taxcom_docflows td ON td.edo_document_id = eod.id
where eod.discrepancy_state = 'Active'
and eod.id = :document_id
";

			var query = uow.Session.CreateSQLQuery(sql)
				.MapParametersToNode<EdoDiscrepancyNode>()
				.Map("order_id", x => x.OrderId, NHibernateUtil.Int32)
				.Map("delivery_date", x => x.DeliveryDate, NHibernateUtil.DateTime)
				.Map("order_status", x => x.OrderStatus, new EnumStringType<OrderStatus>())
				.Map("order_task_id", x => x.DocumentEdoTaskId, NHibernateUtil.Int32)
				.Map("edo_document_id", x => x.ErpDocflowId, NHibernateUtil.Int32)
				.Map("edo_document_time", x => x.ErpDocflowTime, NHibernateUtil.DateTime)
				.Map("document_status", x => x.ErpDocflowStatus, new EnumStringType<EdoDocumentStatus>())
				.Map("taxcom_docflow_id", x => x.TaxcomDocflowId, NHibernateUtil.Guid)
				.Map("taxcom_docflow_status", x => x.TaxcomDocflowStatus, new EnumStringType<EdoDocFlowStatus>())
				.Map("taxcom_status_time", x => x.TaxcomStatusTime, NHibernateUtil.DateTime)
				.Map("cancellation_offer_message", x => x.CancellationOfferMessage, NHibernateUtil.String)
				.Map("correction_notice_message", x => x.CorrectionNoticeMessage, NHibernateUtil.String)
				.Map("discrepancy_message", x => x.DiscrepancyMessage, NHibernateUtil.String)
				.SetResultTransformer();

			query.SetParameter("document_id", edoDocumentId);
			var result = query.UniqueResult<EdoDiscrepancyNode>();
			return result;
		}

		public FormalEdoRequest GetLastActualFormalEdoRequest(IUnitOfWork uow, int orderId)
		{
			FormalEdoRequest formalEdoRequestAlias = null;
			EdoTask edoTaskAlias = null;

			var request = uow.Session.QueryOver(() => formalEdoRequestAlias)
				.Left.JoinAlias(() => formalEdoRequestAlias.Task, () => edoTaskAlias)
				.Where(() => formalEdoRequestAlias.Order.Id == orderId)
				.WhereRestrictionOn(() => edoTaskAlias.Status).Not.IsIn(EdoTaskStatuses.Inactive)
				.OrderBy(() => formalEdoRequestAlias.Time).Desc
				.Take(1)
				.SingleOrDefault();

			return request;
		}

		public IEnumerable<string> GetGtinsInOrder(IUnitOfWork uow, int orderId)
		{
			GtinEntity gtinAlias = null;
			NomenclatureEntity nomenclatureAlias = null;
			OrderItemEntity orderItemAlias = null;

			var gtins = uow.Session.QueryOver(() => gtinAlias)
				.JoinAlias(() => gtinAlias.Nomenclature, () => nomenclatureAlias)
				.JoinEntityAlias(() => orderItemAlias, () => orderItemAlias.Nomenclature.Id == nomenclatureAlias.Id)
				.Where(() => orderItemAlias.Order.Id == orderId)
				.Select(x => x.GtinNumber)
				.List<string>();

			return gtins;
		}
	}
}
