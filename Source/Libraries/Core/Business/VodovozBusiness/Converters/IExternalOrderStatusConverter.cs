using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Converters
{
	public interface IExternalOrderStatusConverter
	{
		ExternalOrderStatus ConvertOnlineOrderStatus(OnlineOrderStatus onlineOrderStatus);
		ExternalOrderStatus ConvertOrderStatus(OrderStatus orderStatus);
	}
}
