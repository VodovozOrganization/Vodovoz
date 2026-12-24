using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Sale;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrderTemplateStatusDescriptionFactory
	{
		public string GetTemplateStatusDescription(
			int onlineOrderId,
			CloudPaymentsDecline decline,
			(OnlineOrderTemplateStatus TemplateStatus, TokenState TokenState) templateState
			)
		{
			if(templateState.TemplateStatus != OnlineOrderTemplateStatus.RequiresAttention)
			{
				return null;
			}

			// проблема с оплатой: текст отказа банка или фолбэк
			if(templateState.TokenState == TokenState.Problem)
			{
				return decline?.ClientMessage
					?? OnlineOrderTemplateStatusDescription.TokenProblemDescription.CardNotLinked;
			}

			// расхождение параметров шаблона
			return OnlineOrderTemplateStatusDescription.RequiresAttentionDescription.ParameterDiscrepancy;
		}
	}
}