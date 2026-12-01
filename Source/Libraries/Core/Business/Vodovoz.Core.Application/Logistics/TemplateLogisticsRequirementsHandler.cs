using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Logistic;
using VodovozBusiness.Services.Logistics;

namespace Vodovoz.Core.Application.Logistics
{
	public class TemplateLogisticsRequirementsHandler : LogisticsRequirementsHandlerBase, ITemplateLogisticsRequirementsHandler
	{
		public TemplateLogisticsRequirementsHandler(
			IUnitOfWorkFactory unitOfWorkFactory
			) : base(unitOfWorkFactory)
		{ }
		
		public void AddLogisticsRequirements(OnlineOrderTemplate template, ILogisticsRequirementsSource source)
		{
			template.LogisticsRequirements = GetLogisticsRequirements(source);
		}
		
		public override LogisticsRequirements GetLogisticsRequirements(ILogisticsRequirementsSource source)
		{
			if(source.Counterparty is null
				|| (!source.IsSelfDelivery && source.DeliveryPoint is null))
			{
				return new LogisticsRequirements();
			}
			
			return base.GetLogisticsRequirements(source);
		}
	}
}
