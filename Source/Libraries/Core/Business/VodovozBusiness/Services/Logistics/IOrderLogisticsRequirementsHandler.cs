using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Domain.Orders;

namespace VodovozBusiness.Services.Logistics
{
	public interface IOrderLogisticsRequirementsHandler
	{
		/// <summary>
		/// Добавление логистических требований
		/// </summary>
		/// <param name="order"></param>
		void AddLogisticsRequirements(Order order);

		/// <summary>
		/// Получение логистических требований для заказа
		/// </summary>
		LogisticsRequirements GetLogisticsRequirements(Order order);
	}
}
