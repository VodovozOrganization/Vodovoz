using QS.Commands;
using QS.Navigation;
using QS.ViewModels.Dialog;
using System;
using System.Data.Bindings.Collections.Generic;
using System.Linq;

namespace Vodovoz.Presentation.ViewModels.PaymentTypes
{
	public partial class SelectPaymentTypeViewModel : WindowDialogViewModelBase
	{
		public event EventHandler<PaymentTypeSelectedEventArgs> PaymentTypeSelected;
		public event Action UpdateWidgetsAction;
		public event Action ConfigureWidgetsAction;

		public SelectPaymentTypeViewModel(INavigationManager navigation) : base(navigation)
		{
			Title = "Укажите форму оплаты";
			WindowPosition = QS.Dialog.WindowGravity.None;
			SelectPaymentTypeCommand = new DelegateCommand<object>(SelectPaymentType);
		}

		public Type? EnumPaymentType { get; private set; }

		public void SetEnumPaymentType(Type type, params object[] excludedPaymentTypes)
		{
			EnumPaymentType = type;
			ExcludedPaymentTypes.Clear();
			
			foreach(var excludedPaymentType in excludedPaymentTypes)
			{
				ExcludedPaymentTypes.Add(excludedPaymentType);
			}

			ConfigureWidgetsAction?.Invoke();
		}
		
		public GenericObservableList<object> ExcludedPaymentTypes { get; } = new GenericObservableList<object>();

		public void AddExcludedPaymentTypes(params object[] paymentTypes)
		{
			var paymentTypesToAdd = paymentTypes.Where(x => !ExcludedPaymentTypes.Contains(x)).ToArray();

			foreach(var paymentTypeToAdd in paymentTypesToAdd)
			{
				ExcludedPaymentTypes.Add(paymentTypeToAdd);
			}
			
			UpdateWidgetsAction?.Invoke();
		}

		public void RemoveExcludedPaymentTypes(params object[] paymentTypes)
		{
			var paymentTypesToRemove = paymentTypes.Where(x => ExcludedPaymentTypes.Contains(x)).ToArray();

			foreach(var paymentTypeToAdd in paymentTypesToRemove)
			{
				ExcludedPaymentTypes.Remove(paymentTypeToAdd);
			}
			
			UpdateWidgetsAction?.Invoke();
		}

		public DelegateCommand<object> SelectPaymentTypeCommand { get; }

		private void SelectPaymentType(object paymentType)
		{
			PaymentTypeSelected?.Invoke(this, new PaymentTypeSelectedEventArgs(paymentType));
			Close(false, CloseSource.Self);
		}
	}
}
