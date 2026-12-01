using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Services.Logistics;

namespace Vodovoz.Core.Application.Logistics
{
	public class OrderLogisticsRequirementsHandler : LogisticsRequirementsHandlerBase, IOrderLogisticsRequirementsHandler
	{
		public OrderLogisticsRequirementsHandler(
			IUnitOfWorkFactory unitOfWorkFactory
			) : base(unitOfWorkFactory)
		{ }
		
		public void AddLogisticsRequirements(Order order)
		{
			order.LogisticsRequirements = GetLogisticsRequirements(order);
		}
		
		public LogisticsRequirements GetLogisticsRequirements(Order order)
		{
			if(order.LogisticsRequirements != null && order.IsCopiedFromUndelivery)
			{
				return order.LogisticsRequirements;
			}

			if(order.Client == null || !order.SelfDelivery && order.DeliveryPoint == null)
			{
				return new LogisticsRequirements();
			}
			
			return base.GetLogisticsRequirements(order);
		}
	}
}
