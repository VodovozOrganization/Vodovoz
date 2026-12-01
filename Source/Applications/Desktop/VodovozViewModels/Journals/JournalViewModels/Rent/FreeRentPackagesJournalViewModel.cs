using NHibernate;
using NHibernate.Transform;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Journal;
using QS.Project.Services;
using QS.Services;
using System;
using NHibernate.Criterion;
using Vodovoz.Core.Domain.BasicHandbooks;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.Journals.Nodes.Rent;
using Vodovoz.ViewModels.ViewModels.Rent;

namespace Vodovoz.ViewModels.Journals.JournalViewModels.Rent
{
	public class FreeRentPackagesJournalViewModel
		: EntityJournalViewModelBase<FreeRentPackage, FreeRentPackageViewModel, FreeRentPackagesJournalNode>
	{
		private readonly FreeRentPackagesFilterViewModel _filterViewModel;

		public FreeRentPackagesJournalViewModel(
			IUnitOfWorkFactory unitOfWorkFactory,
			IInteractiveService interactiveService,
			INavigationManager navigationManager,
			FreeRentPackagesFilterViewModel freeRentPackagesFilterViewModel,
			ICurrentPermissionService currentPermissionService = null,
			IDeleteEntityService deleteEntityService = null,
			Action<FreeRentPackagesFilterViewModel> filterConfig = null)
			: base(unitOfWorkFactory, interactiveService, navigationManager, deleteEntityService, currentPermissionService)
		{
			_filterViewModel = freeRentPackagesFilterViewModel
				?? throw new ArgumentNullException(nameof(freeRentPackagesFilterViewModel));

			JournalFilter = _filterViewModel;

			if(filterConfig != null)
			{
				_filterViewModel.ConfigureWithoutFiltering(filterConfig);
			}

			_filterViewModel.OnFiltered += OnFilterViewModelFiltered;
		}

		private void OnFilterViewModelFiltered(object sender, EventArgs e)
		{
			Refresh();
		}

		protected override IQueryOver<FreeRentPackage> ItemsQuery(IUnitOfWork unitOfWork)
		{
			FreeRentPackagesJournalNode resultAlias = null;
			EquipmentKind equipmentKindAlias = null;
			FreeRentPackage freePackageAlias = null;

			var query = unitOfWork.Session.QueryOver(() => freePackageAlias)
				.Left.JoinAlias(fp => fp.EquipmentKind, () => equipmentKindAlias)
				.Where(GetSearchCriterion<FreeRentPackage>(fp => fp.Name));
			
			var sentFreePackages = QueryOver.Of<FreeRentPackageOnlineParameters>()
				.Where(fpp => fpp.FreeRentPackage.Id == freePackageAlias.Id)
				.And(fpp => fpp.PackageOnlineAvailability != null)
				.Select(fpp => fpp.Id)
				.Take(1);

			if(!_filterViewModel.ShowArchieved)
			{
				query.Where(x => !x.IsArchive);
			}
			
			if(_filterViewModel.OnlySentToExternalSource)
			{
				query.WithSubquery.WhereExists(sentFreePackages);
			}

			return query.SelectList(list => list
					.Select(fp => fp.Id).WithAlias(() => resultAlias.Id)
					.Select(fp => fp.Name).WithAlias(() => resultAlias.Name)
					.Select(() => equipmentKindAlias.Name).WithAlias(() => resultAlias.EquipmentKindName)
					.Select(fp => fp.IsArchive).WithAlias(() => resultAlias.IsArchive))
				.OrderBy(fp => fp.Name).Asc
				.TransformUsing(Transformers.AliasToBean<FreeRentPackagesJournalNode>());
		}
	}
}
