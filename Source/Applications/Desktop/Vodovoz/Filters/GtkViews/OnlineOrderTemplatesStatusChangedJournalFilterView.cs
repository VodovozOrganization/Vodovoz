using Gamma.Widgets;
using Gamma.Widgets.Additions;
using QS.Views.GtkUI;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.ViewModels.Journals.FilterViewModels.Sales;

namespace Vodovoz.Filters.GtkViews
{
	[System.ComponentModel.ToolboxItem(true)]
	public partial class OnlineOrderTemplatesStatusChangedJournalFilterView : FilterViewBase<OnlineOrderTemplatesStatusChangedJournalFilterViewModel>
	{
		public OnlineOrderTemplatesStatusChangedJournalFilterView(
			OnlineOrderTemplatesStatusChangedJournalFilterViewModel viewModel) : base(viewModel)
		{
			Build();
			Configure();
		}

		private void Configure()
		{
			dateRangePickerStatusChangedTime.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.StartDate, w => w.StartDateOrNull)
				.AddBinding(vm => vm.EndDate, w => w.EndDateOrNull)
				.InitializeFromSource();

			ConfigureStatusChangedTypesWidgets();
		}

		private void ConfigureStatusChangedTypesWidgets()
		{
			frame1.WidthRequest = 200;
			var listView = new EnumCheckList();
			listView.EnumType = typeof(OnlineOrderTemplateStatusChangedType);
			listView.Show();
			scrolledwindowEvents.Add(listView);

			listView.Binding
				.AddBinding(ViewModel, vm => vm.SelectedStatusChangedTypes, w => w.SelectedValuesList, new EnumsListConverter<OnlineOrderTemplateStatusChangedType>())
				.InitializeFromSource();
		}
	}
}
