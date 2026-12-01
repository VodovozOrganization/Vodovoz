using System;
using System.Collections.Generic;
using Core.Infrastructure;
using Gamma.GtkWidgets;
using QS.Views.Dialog;
using Vodovoz.Presentation.ViewModels.PaymentTypes;

namespace Vodovoz.Views
{
	public partial class SelectPaymentTypeWindowView : DialogViewBase<SelectPaymentTypeViewModel>
	{
		private const int _defaultWidth = 210;
		private IReadOnlyDictionary<object, yButton> _buttons;

		public SelectPaymentTypeWindowView(SelectPaymentTypeViewModel viewModel) : base(viewModel)
		{
			Build();
			WidthRequest = _defaultWidth;
			ViewModel.ConfigureWidgetsAction += OnViewModelConfigureWidgetsAction;
			ViewModel.UpdateWidgetsAction += OnViewModelUpdateWidgetsAction;

			OnViewModelConfigureWidgetsAction();

			ybuttonCash.Visible = false;
			ybuttonTerminal.Visible = false;
			ybuttonDriverApplication.Visible = false;
			ybuttonSmsQr.Visible = false;
			ybuttonPaidOnline.Visible = false;
			ybuttonBarter.Visible = false;
			ybuttonContractDocumentation.Visible = false;
			ybuttonCashless.Visible = false;
		}

		private void OnViewModelConfigureWidgetsAction()
		{
			if(ViewModel.EnumPaymentType is null)
			{
				return;
			}
			
			var buttons = new Dictionary<object, yButton>();
			_buttons = buttons;
			
			foreach(var paymentType in Enum.GetValues(ViewModel.EnumPaymentType))
			{
				var btn = new yButton();

				btn.Label = paymentType.GetDisplayName(ViewModel.EnumPaymentType);
				btn.BindCommand(ViewModel.SelectPaymentTypeCommand, () => paymentType);
				btn.Sensitive = true;
				btn.Visible = ViewModel.ExcludedPaymentTypes.Contains(paymentType);
				
				buttons.Add(paymentType, btn);
				btn.Show();
				vbox2.Add(btn);
				
				var box = (Gtk.Box.BoxChild)vbox2[btn];
				box.Expand = false;
				box.Fill = false;
			}
		}

		private void OnViewModelUpdateWidgetsAction()
		{
			foreach(var keyPairValue in _buttons)
			{
				if(ViewModel.ExcludedPaymentTypes.Contains(keyPairValue.Key))
				{
					keyPairValue.Value.Visible = false;
					continue;
				}

				keyPairValue.Value.Visible = true;
			}
		}
	}
}
