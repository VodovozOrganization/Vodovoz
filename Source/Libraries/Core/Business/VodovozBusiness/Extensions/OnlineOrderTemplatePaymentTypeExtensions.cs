using System;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;

namespace VodovozBusiness.Extensions
{
	public static class OnlineOrderTemplatePaymentTypeExtensions
	{
		public static OnlineOrderPaymentType ToOnlineOrderPaymentType(this OnlineOrderTemplatePaymentType source)
		{
			switch(source)
			{
				case OnlineOrderTemplatePaymentType.Cash:
					return OnlineOrderPaymentType.Cash;
				case OnlineOrderTemplatePaymentType.Terminal:
					return OnlineOrderPaymentType.Terminal;
				case OnlineOrderTemplatePaymentType.PaidOnline:
				case OnlineOrderTemplatePaymentType.Sbp:
					return OnlineOrderPaymentType.PaidOnline;
				default:
					throw new InvalidOperationException(
						$"Не зарегистрирована конвертация {source} в {nameof(OnlineOrderPaymentType)}. Смотри {nameof(OnlineOrderTemplatePaymentTypeExtensions)}");
			}
		}
		
		public static PaymentType ToOrderPaymentType(this OnlineOrderTemplatePaymentType source)
		{
			switch(source)
			{
				case OnlineOrderTemplatePaymentType.Cash:
					return PaymentType.Cash;
				case OnlineOrderTemplatePaymentType.Terminal:
					return PaymentType.Terminal;
				case OnlineOrderTemplatePaymentType.PaidOnline:
				case OnlineOrderTemplatePaymentType.Sbp:
					return PaymentType.PaidOnline;
				default:
					throw new InvalidOperationException(
						$"Не зарегистрирована конвертация {source} в {nameof(PaymentType)}. Смотри {nameof(OnlineOrderTemplatePaymentTypeExtensions)}");
			}
		}
	}
}
