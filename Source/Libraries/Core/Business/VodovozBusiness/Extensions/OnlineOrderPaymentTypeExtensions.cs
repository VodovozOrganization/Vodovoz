using System;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;

namespace Vodovoz.Extensions
{
	public static class OnlineOrderPaymentTypeExtensions
	{
		public static PaymentType ToOrderPaymentType(this OnlineOrderPaymentType onlineOrderPaymentType)
		{
			switch(onlineOrderPaymentType)
			{
				case OnlineOrderPaymentType.Cash:
					return PaymentType.Cash;
				case OnlineOrderPaymentType.Terminal:
					return PaymentType.Terminal;
				case OnlineOrderPaymentType.PaidOnline:
					return PaymentType.PaidOnline;
				default:
					throw new InvalidOperationException(
						GetInvalidOperationExceptionMessage(onlineOrderPaymentType, nameof(PaymentType)));
			}
		}
		
		public static OnlineOrderTemplatePaymentType ToTemplatePaymentType(
			this OnlineOrderPaymentType source,
			OnlinePaymentSource? onlinePaymentSource
			)
		{
			switch(source)
			{
				case OnlineOrderPaymentType.Cash:
					return OnlineOrderTemplatePaymentType.Cash;
				case OnlineOrderPaymentType.Terminal:
					return OnlineOrderTemplatePaymentType.Terminal;
				case OnlineOrderPaymentType.PaidOnline:
					//TODO у нас же нет признака оплаты из CloudPayments по СБП
					if(!onlinePaymentSource.HasValue
						|| onlinePaymentSource != OnlinePaymentSource.FromMobileApp)
					{
						return OnlineOrderTemplatePaymentType.PaidOnline;
					}

					return OnlineOrderTemplatePaymentType.Sbp;
				default:
					throw new InvalidOperationException(GetInvalidOperationExceptionMessage(source, nameof(OnlineOrderTemplatePaymentType)));
			}
		}

		private static string GetInvalidOperationExceptionMessage(Enum source, string convertingTo)
		{
			return $"Не зарегистрирована конвертация {source.ToString()} в {convertingTo}. Смотри {nameof(OnlineOrderPaymentTypeExtensions)}";
		}
	}
}
