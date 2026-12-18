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
			OnlineOrderTemplateStatus templateStatus
			)
		{
			switch(templateStatus)
			{
				case OnlineOrderTemplateStatus.PaymentProblem:
					return decline?.ClientMessage;
				case OnlineOrderTemplateStatus.ManualProcessing:
					return OnlineOrderTemplateStatusDescription.ManualProcessingDescription.AutoOrderUnPaid(onlineOrderId);
				default:
					return null;
			}
		}
	}
}
