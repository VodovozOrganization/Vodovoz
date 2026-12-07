using System;
using System.Linq;
using NHibernate;
using NHibernate.Criterion;
using NHibernate.Transform;
using QS.Dialog;
using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.DB;
using QS.Project.Domain;
using QS.Project.Journal;
using QS.Services;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Orders;
using Vodovoz.NHibernateProjections.Employees;
using Vodovoz.Settings.Employee;
using Vodovoz.ViewModels.Journals.FilterViewModels.Sales;
using Vodovoz.ViewModels.Journals.JournalNodes.Sales;
using Vodovoz.ViewModels.ViewModels.Common;
using Vodovoz.ViewModels.ViewModels.Orders;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Sale
{
	public class OnlineOrderTemplatesJournalViewModel :
		EntityJournalViewModelBase<OnlineOrderTemplate, OnlineOrderTemplateViewModel, OnlineOrderTemplatesJournalNode>
	{
		private readonly OnlineOrderTemplatesJournalFilterViewModel _filterViewModel;
		private readonly IInteractiveService _interactiveService;
		private IPermissionResult _permissionResult;
		private readonly int[] _employeeFromSourceIds;

		public OnlineOrderTemplatesJournalViewModel(
			OnlineOrderTemplatesJournalFilterViewModel filterViewModel,
			IUnitOfWorkFactory unitOfWorkFactory,
			IInteractiveService interactiveService,
			INavigationManager navigationManager,
			ICurrentPermissionService currentPermissionService,
			IEmployeeSettings employeeSettings,
			Action<OnlineOrderTemplatesJournalFilterViewModel> filterParams = null
			) : base(unitOfWorkFactory, interactiveService, navigationManager, currentPermissionService: currentPermissionService)
		{
			_filterViewModel = filterViewModel ?? throw new ArgumentNullException(nameof(filterViewModel));
			_interactiveService = interactiveService;
			_employeeFromSourceIds = new[]
			{
				employeeSettings.VodovozWebSiteEmployee,
				employeeSettings.MobileAppEmployee,
				employeeSettings.KulerSaleWebSiteEmployee,
				employeeSettings.AiBotEmployee
			};
			
			ConfigureFilter(filterParams);
			SearchEnabled = false;
		}

		protected override IQueryOver<OnlineOrderTemplate> ItemsQuery(IUnitOfWork uow)
		{
			OnlineOrderTemplate templateAlias = null;
			Counterparty counterpartyAlias = null;
			Employee employeeAlias = null;
			DeliveryPoint deliveryPointAlias = null;
			DeliverySchedule deliveryScheduleAlias = null;
			OnlineOrderTemplatesJournalNode resultAlias = null;

			var query = uow.Session.QueryOver(() => templateAlias)
				.JoinEntityAlias(() => counterpartyAlias, () => templateAlias.CounterpartyId == counterpartyAlias.Id)
				.JoinEntityAlias(() => employeeAlias, () => templateAlias.AuthorId == employeeAlias.Id)
				.JoinEntityAlias(() => deliveryPointAlias, () => templateAlias.DeliveryPointId == deliveryPointAlias.Id)
				.JoinEntityAlias(() => deliveryScheduleAlias, () => templateAlias.Schedule.DeliveryScheduleId == deliveryScheduleAlias.Id)
			;

			var employeeProjection = Projections.Conditional(
				Restrictions.In(Projections.Property(() => employeeAlias.Id), _employeeFromSourceIds),
				CustomProjections.Concat_WS(
					" ",
					() => employeeAlias.LastName,
					() => employeeAlias.Name,
					() => employeeAlias.Patronymic),
				EmployeeProjections.EmployeeLastNameWithInitials);

			if(_filterViewModel != null)
			{
				var templateId = _filterViewModel.TemplateId;
				if(templateId.HasValue)
				{
					query.Where(t => t.Id == templateId.Value);
				}

				if(_filterViewModel.Counterparty != null)
				{
					query.Where(t => t.CounterpartyId == _filterViewModel.Counterparty.Id);
				}

				if(_filterViewModel.DeliveryPoint != null)
				{
					query.Where(t => t.DeliveryPointId == _filterViewModel.DeliveryPoint.Id);
				}
				
				var paymentType = _filterViewModel.PaymentType;
				if(paymentType.HasValue)
				{
					query.Where(t => t.PaymentType == paymentType.Value);
				}
				
				var status = _filterViewModel.TemplateStatus;
				if(status.HasValue)
				{
					query.Where(t => t.Status == status.Value);
				}
			}
			
			query.SelectList(list => list
				.SelectGroup(t => t.Id).WithAlias(() => resultAlias.Id)
				.Select(() => counterpartyAlias.FullName).WithAlias(() => resultAlias.CounterpartyName)
				.Select(() => deliveryPointAlias.CompiledAddress).WithAlias(() => resultAlias.CompiledAddress)
				.Select(t => t.Status).WithAlias(() => resultAlias.Status)
				.Select(() => deliveryScheduleAlias.Name).WithAlias(() => resultAlias.DeliveryTime)
				.Select(t => t.Schedule.Weekday).WithAlias(() => resultAlias.Weekday)
				.Select(t => t.Schedule.RepeatEveryWeeks).WithAlias(() => resultAlias.RepeatEveryWeeks)
				.Select(t => t.Schedule.DayOfMonth).WithAlias(() => resultAlias.DayOfMonth)
				.Select(t => t.IsSelfDelivery).WithAlias(() => resultAlias.IsSelfDelivery)
				.Select(t => t.ContactPhone).WithAlias(() => resultAlias.ContactPhone)
				.Select(t => t.PaymentType).WithAlias(() => resultAlias.PaymentType)
				.Select(t => t.LastOnlineOrderId).WithAlias(() => resultAlias.LastOnlineOrderIdFromTemplate)
				.Select(t => t.Version).WithAlias(() => resultAlias.LastChangesDate)
				.Select(employeeProjection).WithAlias(() => resultAlias.Author)
			)
			.TransformUsing(Transformers.AliasToBean<OnlineOrderTemplatesJournalNode>());

			return query;
		}

		protected override void CreateNodeActions()
		{
			_permissionResult = CurrentPermissionService.ValidateEntityPermission(typeof(OnlineOrderTemplate));
			
			NodeActionsList.Clear();
			CreateDefaultSelectAction();
			CreateAddAction();
			CreateEditAction();
			CreateActiveInactiveAction();
			CreateArchiveAction();
		}
		
		protected override void CreateEntityDialog()
		{
			NavigationManager.OpenViewModel<OnlineOrderTemplateViewModel, IEntityViewModelContext>(
				this, EntityViewModelContext.Create(typeof(OnlineOrderTemplate), UnitOfWorkFactory));
		}
		
		protected override void EditEntityDialog(OnlineOrderTemplatesJournalNode node)
		{
			NavigationManager.OpenViewModel<OnlineOrderTemplateViewModel, IEntityViewModelContext>(
				this, EntityViewModelContext.Create(typeof(OnlineOrderTemplate), UnitOfWorkFactory, node.Id));
		}

		private void CreateAddAction()
		{
			var canCreate = _permissionResult.CanCreate;
			
			var addAction = new JournalAction("Добавить",
				(selected) => canCreate,
				(selected) => VisibleCreateAction,
				(selected) => CreateEntityDialog(),
				"Insert"
			);
			NodeActionsList.Add(addAction);
		}

		private void CreateEditAction()
		{
			var canRead = _permissionResult.CanRead;
			
			var editAction = new JournalAction("Изменить",
				(selected) => canRead && selected.Any(),
				(selected) => VisibleEditAction,
				(selected) => selected
					.Cast<OnlineOrderTemplatesJournalNode>()
					.ToList()
					.ForEach(EditEntityDialog)
			);
			NodeActionsList.Add(editAction);

			if(SelectionMode == JournalSelectionMode.None)
			{
				RowActivatedAction = editAction;
			}
		}

		//TODO-5696 переделать логику под новые реалии приостановки и возобновления автозакзов
		private void CreateActiveInactiveAction()
		{
			var canUpdate = _permissionResult.CanUpdate;
			
			var activeInactiveAction = new JournalAction("Приостановить/Активировать",
				(selected) => canUpdate && selected.Any(),
				(selected) => true,
				(selected) =>
				{
					var changed = 0;

					foreach(OnlineOrderTemplatesJournalNode node in selected)
					{
						var template = UoW.GetById<OnlineOrderTemplate>(node.Id);
						UoW.Save(template);
						changed++;
					}

					if(changed > 0)
					{
						UoW.Commit();
					}
				});
			
			NodeActionsList.Add(activeInactiveAction);
		}

		//TODO-5696 переделать логику под новые реалии архивации автозаказов
		private void CreateArchiveAction()
		{
			var canUpdate = _permissionResult.CanUpdate;
			
			var archiveAction = new JournalAction("Архивировать",
				selected => canUpdate
					&& selected
						.Cast<OnlineOrderTemplatesJournalNode>()
						.Any(x => !x.IsArchive),
				selected => true,
				selected =>
				{
					if(!_interactiveService.Question("Архивирование нельзя будет отменить. Вы уверены?"))
					{
						return;
					}

					var changed = 0;

					foreach(OnlineOrderTemplatesJournalNode node in selected)
					{
						if(!node.IsArchive)
						{
							var template = UoW.GetById<OnlineOrderTemplate>(node.Id);
							UoW.Save(template);
							changed++;
						}
					}

					if(changed > 0)
					{
						UoW.Commit();
					}
				});
			
			NodeActionsList.Add(archiveAction);
		}

		private void ConfigureFilter(Action<OnlineOrderTemplatesJournalFilterViewModel> filterParams)
		{
			if(_filterViewModel is null) return;
			_filterViewModel.SetJournal(this);
			filterParams?.Invoke(_filterViewModel);
			_filterViewModel.OnFiltered += OnFilterViewModelFiltered;
			JournalFilter = _filterViewModel;
			JournalFilter.IsShow = true;
		}
		
		private void OnFilterViewModelFiltered(object sender, EventArgs e)
		{
			Refresh();
		}
	}
}
