using System;
using NHibernate;
using NHibernate.Transform;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Journal;
using QS.Services;
using Vodovoz.Domain.Orders;
using Vodovoz.ViewModels.Journals.JournalNodes.Sales;
using Vodovoz.ViewModels.ViewModels.Sale;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Sale
{
	public class OnlineOrdersTemplatesArchivingReasonsJournalViewModel
		: EntityJournalViewModelBase<
			OnlineOrderTemplateArchivingReason,
			OnlineOrderTemplateArchivingReasonViewModel,
			OnlineOrdersTemplatesArchivingReasonsJournalNode>
	{
		public OnlineOrdersTemplatesArchivingReasonsJournalViewModel(
			IUnitOfWorkFactory unitOfWorkFactory,
			IInteractiveService interactiveService,
			INavigationManager navigationManager,
			ICurrentPermissionService currentPermissionService
			) : base(unitOfWorkFactory, interactiveService, navigationManager, currentPermissionService: currentPermissionService)
		{
			if(unitOfWorkFactory is null)
			{
				throw new ArgumentNullException(nameof(unitOfWorkFactory));
			}
			if(navigationManager is null)
			{
				throw new ArgumentNullException(nameof(navigationManager));
			}

			TabName = "Журнал причин архивации шаблонов автозаказов";

			SearchEnabled = false;
			
			//Пока не создаю полноценные, вью/вью модель, поэтому закрываю создание и редактирование
			VisibleCreateAction = false;
			VisibleEditAction = false;
			VisibleDeleteAction = false;
		}

		protected override void CreateNodeActions()
		{
			NodeActionsList.Clear();
			CreateDefaultSelectAction();
		}

		protected override IQueryOver<OnlineOrderTemplateArchivingReason> ItemsQuery(IUnitOfWork uow)
		{
			OnlineOrdersTemplatesArchivingReasonsJournalNode resultAlias = null;

			var query = uow.Session.QueryOver<OnlineOrderTemplateArchivingReason>()
				.SelectList(list => list
					.Select(r => r.Id).WithAlias(() => resultAlias.Id)
					.Select(r => r.IsArchive).WithAlias(() => resultAlias.IsArchive)
					.Select(r => r.Name).WithAlias(() => resultAlias.Name))
				.TransformUsing(Transformers.AliasToBean<OnlineOrdersTemplatesArchivingReasonsJournalNode>());

			return query;
		}
	}
}
