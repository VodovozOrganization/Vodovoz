using System;
using Gamma.GtkWidgets;
using QS.Views.Dialog;
using Vodovoz.ViewModels.ViewModels.Orders;

namespace Vodovoz.Views.Sale
{
	[System.ComponentModel.ToolboxItem(true)]
	public partial class ChooseOnlineOrderTemplateResumeDatesWindowView : DialogViewBase<ChooseOnlineOrderTemplateResumeDatesWindowViewModel>
	{
		public ChooseOnlineOrderTemplateResumeDatesWindowView(
			ChooseOnlineOrderTemplateResumeDatesWindowViewModel viewModel) : base(viewModel)
		{
			Build();
			Configure();
		}

		private void Configure()
		{
			WidthRequest = 500;
			HeightRequest = 250;
			
			btnResume.BindCommand(ViewModel.ResumeCommand);
			btnCancel.BindCommand(ViewModel.CancelCommand);

			ConfigureDatesWidgets();
		}

		private void ConfigureDatesWidgets()
		{
			yRadioButton firstDateWidget = null;
			
			for(var i = 0; i < ViewModel.ResumeDates.Count; i++)
			{
				var dateWidget = new yRadioButton(ViewModel.ResumeDates[i]);

				if(firstDateWidget is null)
				{
					firstDateWidget = dateWidget;
					OnDateWidgetToggled(dateWidget, EventArgs.Empty);
				}
				
				dateWidget.Label = ViewModel.ResumeDates[i].DeliveryScheduleText;
				dateWidget.Group = firstDateWidget.Group;
				dateWidget.Toggled += OnDateWidgetToggled;
				dateWidget.Show();
				
				vboxDates.Add(dateWidget);
			}
		}

		private void OnDateWidgetToggled(object sender, EventArgs e)
		{
			if(sender is yRadioButton button && button.Active)
			{
				ViewModel.SelectedResumeDate = ((DateTime DeliveryDate, string DeliveryScheduleText))button.Tag;
			}
		}
	}
}
