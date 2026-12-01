using System;
using System.Linq;
using Autofac;
using NHibernate;
using NHibernate.Criterion;
using NHibernate.Transform;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Domain;
using QS.Project.Journal;
using QS.Project.Journal.DataLoader;
using QS.Services;
using Vodovoz.Domain.Goods.PromotionalSetsOnlineParameters;
using Vodovoz.Domain.Orders;
using Vodovoz.ViewModels.Journals.FilterViewModels.Goods;
using Vodovoz.ViewModels.Journals.JournalNodes.Goods;
using Vodovoz.ViewModels.ViewModels.Goods;
using VodovozInfrastructure.StringHandlers;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Goods
{
	public class PromotionalSetsJournalViewModel : SingleEntityJournalViewModelBase<PromotionalSet, PromotionalSetViewModel, PromotionalSetJournalNode>
	{
		private readonly PromotionalSetsJournalFilterViewModel _filterViewModel;
		private readonly ILifetimeScope _lifetimeScope;
		
		public PromotionalSetsJournalViewModel(
			PromotionalSetsJournalFilterViewModel filterViewModel,
			IUnitOfWorkFactory unitOfWorkFactory, 
			ICommonServices commonServices,
			ILifetimeScope lifetimeScope,
			INavigationManager navigationManager,
			Action<PromotionalSetsJournalFilterViewModel> filterParams,
			bool hideJournalForOpenDialog = false,
			bool hideJournalForCreateDialog = false)
			: base(unitOfWorkFactory, commonServices, hideJournalForOpenDialog, hideJournalForCreateDialog, navigationManager)
		{
			_filterViewModel = filterViewModel ?? throw new ArgumentNullException(nameof(filterViewModel));
			_lifetimeScope = lifetimeScope ?? throw new ArgumentNullException(nameof(lifetimeScope));
			
			if(filterParams != null)
			{
				_filterViewModel.ConfigureWithoutFiltering(filterParams);
			}
			
			_filterViewModel.OnFiltered += OnFilterViewModelFiltered;
			//JournalFilter = _filterViewModel;
			
			TabName = "Промонаборы";
			UseSlider = false;

			var threadLoader = DataLoader as ThreadDataLoader<PromotionalSetJournalNode>;
			threadLoader.MergeInOrderBy(x => x.IsArchive, false);
			threadLoader.MergeInOrderBy(x => x.Id, false);

			UpdateOnChanges(typeof(PromotionalSet));
		}

		protected override Func<IUnitOfWork, IQueryOver<PromotionalSet>> ItemsSourceQueryFunction => (uow) => {
			PromotionalSetJournalNode resultAlias = null;
			PromotionalSet promoSetAlias = null;
			DiscountReasonBase reasonAlias = null;

			var query = uow.Session.QueryOver(() => promoSetAlias);
			query.Where(
				GetSearchCriterion<PromotionalSet>(
					x => x.Id
				)
			);

			var sentPromoSets = QueryOver.Of<PromotionalSetOnlineParameters>()
				.Where(pp => pp.PromotionalSet.Id == promoSetAlias.Id)
				.And(pp => pp.PromotionalSetOnlineAvailability != null)
				.Select(pp => pp.Id)
				.Take(1);

			if(!_filterViewModel.ShowArchive)
			{
				query.And(p => !p.IsArchive);
			}
			
			if(_filterViewModel.OnlySentToExternalSource)
			{
				query.WithSubquery.WhereExists(sentPromoSets);
			}

			var result = query.SelectList(list => list
				.Select(p => p.Id).WithAlias(() => resultAlias.Id)
				.Select(p => p.IsArchive).WithAlias(() => resultAlias.IsArchive)
				.Select(p => p.Name).WithAlias(() => resultAlias.Name)
				)
				.TransformUsing(Transformers.AliasToBean<PromotionalSetJournalNode>())
				.OrderBy(p => p.Name).Asc;
			return result;
		};

		protected override Func<PromotionalSetViewModel> CreateDialogFunction => () => new PromotionalSetViewModel(
			EntityUoWBuilder.ForCreate(),
			UnitOfWorkFactory,
			commonServices,
			NavigationManager,
			_lifetimeScope.Resolve<IStringHandler>(),
			_lifetimeScope
		);

		protected override Func<PromotionalSetJournalNode, PromotionalSetViewModel> OpenDialogFunction => node => new PromotionalSetViewModel(
			EntityUoWBuilder.ForOpen(node.Id),
			UnitOfWorkFactory,
			commonServices,
			NavigationManager,
			_lifetimeScope.Resolve<IStringHandler>(),
			_lifetimeScope
	   	);

		protected override void CreateNodeActions()
		{
			NodeActionsList.Clear();
			CreateDefaultSelectAction();
			CreateDefaultAddActions();
			CreateCustomEditAction();
		}

		private void CreateCustomEditAction()
		{
			var editAction = new JournalAction("Изменить",
				(selected) =>
				{
					var selectedNodes = selected.OfType<PromotionalSetJournalNode>();

					if(selectedNodes == null || selectedNodes.Count() != 1)
					{
						return false;
					}

					var selectedNode = selectedNodes.First();

					if(!EntityConfigs.ContainsKey(selectedNode.EntityType))
					{
						return false;
					}

					var config = EntityConfigs[selectedNode.EntityType];

					return config.PermissionResult.CanUpdate || config.PermissionResult.CanRead;
				},
				(selected) => true,
				(selected) =>
				{
					var selectedNodes = selected.OfType<PromotionalSetJournalNode>();

					if(selectedNodes == null || selectedNodes.Count() != 1)
					{
						return;
					}

					var selectedNode = selectedNodes.First();

					if(!EntityConfigs.ContainsKey(selectedNode.EntityType))
					{
						return;
					}

					var config = EntityConfigs[selectedNode.EntityType];
					var foundDocumentConfig = config.EntityDocumentConfigurations.FirstOrDefault(x => x.IsIdentified(selectedNode));

					TabParent.OpenTab(() => foundDocumentConfig.GetOpenEntityDlgFunction().Invoke(selectedNode), this);

					if(foundDocumentConfig.JournalParameters.HideJournalForOpenDialog)
					{
						HideJournal(TabParent);
					}
				}
			);

			if(SelectionMode == JournalSelectionMode.None)
			{
				RowActivatedAction = editAction;
			}

			NodeActionsList.Add(editAction);
		}
		
		private void OnFilterViewModelFiltered(object sender, EventArgs e)
		{
			Refresh();
		}
	}
}
