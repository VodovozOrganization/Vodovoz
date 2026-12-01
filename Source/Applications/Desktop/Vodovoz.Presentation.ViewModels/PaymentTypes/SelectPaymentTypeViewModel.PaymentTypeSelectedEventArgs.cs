using System;

namespace Vodovoz.Presentation.ViewModels.PaymentTypes
{
	public partial class SelectPaymentTypeViewModel
	{
		public class PaymentTypeSelectedEventArgs : EventArgs
		{
			public PaymentTypeSelectedEventArgs(object paymentType)
			{
				PaymentType = paymentType;
			}

			public object PaymentType { get; }
		}
	}
}
