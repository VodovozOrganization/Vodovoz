using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DateTimeHelpers;
using NHibernate;
using NHibernate.Criterion;
using NHibernate.SqlCommand;
using NHibernate.Transform;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Journal;
using QS.Project.Journal.DataLoader;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Orders;
using Vodovoz.NHibernateProjections.Employees;
using Vodovoz.ViewModels.Journals.FilterViewModels.Sales;
using Vodovoz.ViewModels.Journals.JournalNodes.Sales;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Sale
{
	public class OnlineOrderTemplatesStatusChangedJournalViewModel : JournalViewModelBase
	{
		private readonly OnlineOrderTemplatesStatusChangedJournalFilterViewModel _filterViewModel;

		public OnlineOrderTemplatesStatusChangedJournalViewModel(
			OnlineOrderTemplatesStatusChangedJournalFilterViewModel filterViewModel,
			IUnitOfWorkFactory unitOfWorkFactory,
			IInteractiveService interactiveService,
			INavigationManager navigation)
			: base(unitOfWorkFactory, interactiveService, navigation)
		{
			_filterViewModel = filterViewModel ?? throw new ArgumentNullException(nameof(filterViewModel));

			SearchEnabled = false;
			_filterViewModel.IsShow = true;
			JournalFilter = _filterViewModel;
			_filterViewModel.OnFiltered += OnFilterViewModelFiltered;

			Title = "Журнал действий над автозаказами";
			CreateNodeActions();
			//CreatePopupActions();

			DataLoader = new AnyDataLoader<OnlineOrderTemplatesStatusChangedJournalNode>(GetNodes);
		}

		private IList<OnlineOrderTemplatesStatusChangedJournalNode> GetNodes(CancellationToken cancellationToken)
		{
			OnlineOrderTemplateStatusChanged statusChangedAlias = null;
			OnlineOrderTemplate templateAlias = null;
			OnlineOrderTemplateArchivingReason archivingReasonAlias = null;
			Counterparty counterpartyAlias = null;
			Employee employeeAlias = null;
			OnlineOrderTemplatesStatusChangedJournalNode resultAlias = null;

			var query = UoW.Session.QueryOver(() => statusChangedAlias)
				.JoinEntityAlias(() => templateAlias, () => templateAlias.Id == statusChangedAlias.TemplateId)
				.JoinEntityAlias(
					() => employeeAlias,
					() => statusChangedAlias.EmployeeId == employeeAlias.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => counterpartyAlias,
					() => statusChangedAlias.CounterpartyId == counterpartyAlias.Id,
					JoinType.LeftOuterJoin
				)
				.JoinEntityAlias(
					() => archivingReasonAlias,
					() => statusChangedAlias.ArchiveReasonId == archivingReasonAlias.Id,
					JoinType.LeftOuterJoin
				)
			;

			var firstOnlineOrderIdFromTemplate = QueryOver.Of<OnlineOrder>()
				.Where(o => o.Template.Id == templateAlias.Id)
				.Select(o => o.Id)
				.Take(1);

			#region filter

			var startDate = _filterViewModel.StartDate;
			var endDate = _filterViewModel.EndDate;
			
			if(startDate.HasValue)
			{
				query.Where(changed => changed.CreatedOn >= startDate.Value);
			}

			if(endDate.HasValue)
			{
				query.Where(changed => changed.CreatedOn <= endDate.Value.LatestDayTime());
			}

			if(_filterViewModel.SelectedStatusChangedTypes != null
				&& _filterViewModel.SelectedStatusChangedTypes.Any())
			{
				query.WhereRestrictionOn(changed => changed.Type).IsInG(_filterViewModel.SelectedStatusChangedTypes);
			}
			else
			{
				query.Where(changed => changed.Id == -1);
			}

			#endregion
			
			query.SelectList(list => list
				.Select(() => templateAlias.Id).WithAlias(() => resultAlias.Id)
				.Select(() => counterpartyAlias.FullName).WithAlias(() => resultAlias.CounterpartyName)
				.Select(EmployeeProjections.EmployeeLastNameWithInitials).WithAlias(() => resultAlias.EmployeeName)
				.Select(changed => changed.CreatedOn).WithAlias(() => resultAlias.StatusChangedAt)
				.Select(changed => changed.Type).WithAlias(() => resultAlias.StatusChangedType)
				.Select(() => templateAlias.Status).WithAlias(() => resultAlias.TemplateStatus)
				.Select(() => archivingReasonAlias.Name).WithAlias(() => resultAlias.ArchivingReason)
				.SelectSubQuery(firstOnlineOrderIdFromTemplate).WithAlias(() => resultAlias.SourceOnlineOrderId)
			)
			.TransformUsing(Transformers.AliasToBean<OnlineOrderTemplatesStatusChangedJournalNode>());

			return query.List<OnlineOrderTemplatesStatusChangedJournalNode>();
		}

		protected override void CreateNodeActions()
		{
			NodeActionsList.Clear();
		}

		private void OnFilterViewModelFiltered(object sender, EventArgs e)
		{
			Refresh();
		}
	}
}
