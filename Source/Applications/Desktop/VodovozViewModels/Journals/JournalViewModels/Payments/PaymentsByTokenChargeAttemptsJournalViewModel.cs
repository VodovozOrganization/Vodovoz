using System;
using NHibernate;
using NHibernate.SqlCommand;
using NHibernate.Transform;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Journal;
using QS.Project.Journal.DataLoader;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Domain.Employees;
using Vodovoz.NHibernateProjections.Employees;
using Vodovoz.ViewModels.Journals.FilterViewModels.Payments;
using Vodovoz.ViewModels.Journals.JournalNodes.Payments;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Payments
{
	public class PaymentsByTokenChargeAttemptsJournalViewModel : JournalViewModelBase
	{
		private readonly PaymentsByTokenChargeAttemptsJournalFilterViewModel _filterViewModel;

		public PaymentsByTokenChargeAttemptsJournalViewModel(
			PaymentsByTokenChargeAttemptsJournalFilterViewModel filterViewModel,
			IUnitOfWorkFactory unitOfWorkFactory,
			IInteractiveService interactiveService,
			INavigationManager navigation,
			Action<PaymentsByTokenChargeAttemptsJournalFilterViewModel> filterParams = null
			) : base(unitOfWorkFactory, interactiveService, navigation)
		{
			_filterViewModel = filterViewModel ?? throw new ArgumentNullException(nameof(filterViewModel));
			
			var dataLoader = new ThreadDataLoader<PaymentsByTokenChargeAttemptsJournalNode>(unitOfWorkFactory);
			dataLoader.AddQuery(ItemsQuery);
			DataLoader = dataLoader;

			TabName = "Журнал списаний по токену у автозаказов";

			SearchEnabled = false;
			ConfigureFilter(filterParams);
			CreateNodeActions();
			
			UpdateOnChanges(typeof(PaymentByTokenChargeAttempt));
		}

		protected override void CreateNodeActions()
		{
			NodeActionsList.Clear();
		}

		private void ConfigureFilter(Action<PaymentsByTokenChargeAttemptsJournalFilterViewModel> filterParams)
		{
			//JournalFilter = _filterViewModel;
			_filterViewModel.OnFiltered += OnFilterViewModelFiltered;

			if(filterParams != null)
			{
				_filterViewModel.ConfigureWithoutFiltering(filterParams);
			}
		}

		private void OnFilterViewModelFiltered(object sender, EventArgs e)
		{
			Refresh();
		}

		private IQueryOver<PaymentByTokenChargeAttempt> ItemsQuery(IUnitOfWork uow)
		{
			PaymentByTokenChargeAttempt chargeAttempt = null;
			CloudPaymentsDecline decline = null;
			Employee employeeAlias = null;
			PaymentsByTokenChargeAttemptsJournalNode result = null;

			var query = uow.Session.QueryOver(() => chargeAttempt)
				.JoinEntityAlias(() => employeeAlias, () => chargeAttempt.EmployeeInitiatorId == employeeAlias.Id, JoinType.LeftOuterJoin)
				.Left.JoinAlias(charge => charge.Decline, () => decline);

			query.SelectList(list => list
					.Select(charge => charge.Id).WithAlias(() => result.Id)
					.Select(charge => charge.CreatedOn).WithAlias(() => result.CreatedAt)
					.Select(charge => charge.Initiator).WithAlias(() => result.Initiator)
					.Select(charge => charge.AttemptNumber).WithAlias(() => result.Attempt)
					.Select(charge => charge.Amount).WithAlias(() => result.Amount)
					.Select(charge => charge.Result).WithAlias(() => result.Result)
					.Select(charge => charge.TransactionId).WithAlias(() => result.TransactionId)
					.Select(EmployeeProjections.EmployeeLastNameWithInitials).WithAlias(() => result.EmployeeInitiator)
					.Select(() => decline.Code).WithAlias(() => result.Code)
					.Select(() => decline.ClientMessage).WithAlias(() => result.ClientMessage)
				)
				.TransformUsing(Transformers.AliasToBean<PaymentsByTokenChargeAttemptsJournalNode>());

			return query;
		}
	}
}
