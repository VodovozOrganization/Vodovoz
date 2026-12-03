using System;
using CustomerOrders.Contracts.V8.Sale.Templates;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Sale;

namespace CustomerOrdersApi.Library.V8.Extensions
{
	public static class TemplatePaymentTypeExtensions
	{
		public static TemplatePaymentType ToTemplatePaymentType(
			this OnlineOrderPaymentType paymentType,
			OnlinePaymentSource? paymentSource
			)
		{
			switch(paymentType)
			{
				case OnlineOrderPaymentType.Cash:
					return TemplatePaymentType.Cash;
				case OnlineOrderPaymentType.Terminal:
					return TemplatePaymentType.Terminal;
				case OnlineOrderPaymentType.PaidOnline:
					if(paymentSource is OnlinePaymentSource.FromMobileApp
					)
					{
						return TemplatePaymentType.Sbp;
					}

					return TemplatePaymentType.Online;
				default:
					throw new ArgumentOutOfRangeException(
						nameof(OnlineOrderPaymentType),
						paymentType.ToString(),
						"Данное значение онлайн оплаты не поддерживается для перевода в тип оплаты автозаказа");
			}
		}

		public static TemplatePaymentType ToTemplatePaymentType(this OnlineOrderTemplatePaymentType source)
		{
			switch(source)
			{
				case OnlineOrderTemplatePaymentType.Cash:
					return TemplatePaymentType.Cash;
				case OnlineOrderTemplatePaymentType.Terminal:
					return TemplatePaymentType.Terminal;
				case OnlineOrderTemplatePaymentType.PaidOnline:
					return TemplatePaymentType.Online;
				case OnlineOrderTemplatePaymentType.Sbp:
					return TemplatePaymentType.Sbp;
				default:
					throw new ArgumentOutOfRangeException(
						nameof(OnlineOrderTemplatePaymentType),
						source.ToString(),
						"Неизвестный тип оплаты шаблона автозаказа");
			}
		}
	}
}
