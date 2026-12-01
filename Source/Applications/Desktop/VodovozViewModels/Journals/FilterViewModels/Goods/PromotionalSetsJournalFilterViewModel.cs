using QS.Project.Filter;

namespace Vodovoz.ViewModels.Journals.FilterViewModels.Goods
{
	public class PromotionalSetsJournalFilterViewModel : FilterViewModelBase<PromotionalSetsJournalFilterViewModel>
	{
		private bool _showArchive;
		private bool _onlySentToExternalSource;

		/// <summary>
		/// Показывать архивные
		/// </summary>
		public bool ShowArchive
		{
			get => _showArchive;
			set => UpdateFilterField(ref _showArchive, value);
		}
		
		/// <summary>
		/// Можно менять параметр отображения архивных
		/// </summary>
		public bool CanChangeShowArchive { get; set; } = true;
		
		/// <summary>
		/// Показывать только промонаборы, отправляемые в ИПЗ(сайт, МП, бот и т.д.)
		/// </summary>
		public virtual bool OnlySentToExternalSource
		{
			get => _onlySentToExternalSource;
			set => UpdateFilterField(ref _onlySentToExternalSource, value);
		}
		
		/// <summary>
		/// Можно менять параметр отображения только отправляемых в ИПЗ промонаборов
		/// </summary>
		public bool CanChangeOnlySentToExternalSource { get; set; } = true;
	}
}
