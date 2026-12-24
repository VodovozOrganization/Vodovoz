using EmailDebtNotificationWorker.DTO;
using EmailDebtNotificationWorker.Services.Common;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;
using Vodovoz.EntityRepositories.Employees;
using Vodovoz.Settings.Organizations;
using VodovozBusiness.EntityRepositories.Nodes;

namespace EmailDebtNotificationWorker.Services.ClosingDeliveries
{
	public class OrderWithoutShipmentForDebtPreparer : IOrderWithoutShipmentForDebtPreparer
	{
		private readonly IEmployeeRepository _employeeRepository;
		private readonly IGenericRepository<OrderWithoutShipmentForDebt> _orderWithoutShipmentForDebtRepository;
		private readonly IOrganizationSettings _organizationSettings;
		private readonly DebtPaymentRedirectionService _debtPaymentRedirectionService;
		private const int _daysToCheckExistingBills = 3;

		public OrderWithoutShipmentForDebtPreparer(
			IEmployeeRepository employeeRepository,
			IGenericRepository<OrderWithoutShipmentForDebt> orderWithoutShipmentForDebtRepository,
			IOrganizationSettings organizationSettings,
			DebtPaymentRedirectionService debtPaymentRedirectionService)
		{
			_employeeRepository = employeeRepository ?? throw new ArgumentNullException(nameof(employeeRepository));
			_orderWithoutShipmentForDebtRepository = orderWithoutShipmentForDebtRepository ?? throw new ArgumentNullException(nameof(orderWithoutShipmentForDebtRepository));
			_organizationSettings = organizationSettings ?? throw new ArgumentNullException(nameof(organizationSettings));
			_debtPaymentRedirectionService = debtPaymentRedirectionService ?? throw new ArgumentNullException(nameof(debtPaymentRedirectionService));
		}

		public async Task<IReadOnlyList<OrderWithoutShipmentForDebtNotificationInfo>> PrepareInfo(
			IUnitOfWork unitOfWork,
			IReadOnlyCollection<OverdueDebtOverPeriodLimitAggregateNode> overdueDebtAggregateNodes,
			CancellationToken cancellationToken)
		{
			if(!overdueDebtAggregateNodes.Any())
			{
				return Array.Empty<OrderWithoutShipmentForDebtNotificationInfo>();
			}

			var counterpartyIds = overdueDebtAggregateNodes.Select(x => x.Counterparty.Id).ToHashSet();

			var dateFrom = DateTime.Now.AddDays(-_daysToCheckExistingBills);

			var existingOrdersWithoutShipmentForDebt = (await _orderWithoutShipmentForDebtRepository.GetAsync(
				unitOfWork,
				x => x.CreateDate.Value >= dateFrom
				  && counterpartyIds.Contains(x.Client.Id),
				cancellationToken: cancellationToken))
			.Value;

			var notificationInfos = new List<OrderWithoutShipmentForDebtNotificationInfo>(overdueDebtAggregateNodes.Count);

			var author = _employeeRepository.GetEmployeeForCurrentUser(unitOfWork);

			var isAquaLineActive = _debtPaymentRedirectionService.IsAquaLineActive();

			var closingOrganizationsIds = isAquaLineActive
				? new[] { _organizationSettings.VodovozOrganizationId, _organizationSettings.AquaLineOrganizationId }
				: new[] { _organizationSettings.VodovozOrganizationId };

			foreach(var node in overdueDebtAggregateNodes)
			{
				// Если нет долга по организациям, закрывающим поставки, то и по остальным не отправляем
				if(!closingOrganizationsIds.Contains(node.Organization.Id))
				{
					var closingOrganizationNode = overdueDebtAggregateNodes.FirstOrDefault(
						x => closingOrganizationsIds.Contains(x.Organization.Id)
						&& x.Counterparty.Id == node.Counterparty.Id);
					
					if(closingOrganizationNode is null)
					{
						continue;
					}
				}

				var billOrganization = _debtPaymentRedirectionService.IsPaymentRedirected(node.Organization.Id)
					? _debtPaymentRedirectionService.GetAquaLine(unitOfWork)
					: node.Organization;

				// Готовый счёт на Аква Лайн может быть выписан на другую задолженность
				var isNewBillRequired = isAquaLineActive && billOrganization.Id == _organizationSettings.AquaLineOrganizationId;

				var notificationInfo = new OrderWithoutShipmentForDebtNotificationInfo
				{
					OverdueDebtDays = node.OverdueDebtDays,
					OldestDebtOrderDate = node.OldestDebtOrderDate,
					DebtOrganization = node.Organization,
					OrderIds = node.OrderIds,
					OrderWithoutShipmentForDebt = existingOrdersWithoutShipmentForDebt.LastOrDefault(x =>
						!isNewBillRequired
						&& x.Client.Id == node.Counterparty.Id
						&& x.Organization.Id == billOrganization.Id)
				};

				if(notificationInfo.OrderWithoutShipmentForDebt == null)
				{
					var newOrderForDebt = new OrderWithoutShipmentForDebt
					{
						Client = node.Counterparty,
						Organization = billOrganization,
						DebtSum = node.DebtSum,
						Author = author
					};

					await unitOfWork.SaveAsync(newOrderForDebt, cancellationToken: cancellationToken);

					notificationInfo.OrderWithoutShipmentForDebt = newOrderForDebt;
				}

				notificationInfos.Add(notificationInfo);
			}

			return notificationInfos;
		}
	}
}
