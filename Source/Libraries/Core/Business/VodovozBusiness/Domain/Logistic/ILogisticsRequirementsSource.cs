using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Domain.Client;

namespace Vodovoz.Domain.Logistic
{
	public interface ILogisticsRequirementsSource
	{
		/// <summary>
		/// Клиент
		/// </summary>
		Counterparty Counterparty { get; }
		
		/// <summary>
		/// Точка доставки
		/// </summary>
		DeliveryPoint DeliveryPoint { get; }
		
		/// <summary>
		/// Требования к логистике
		/// </summary>
		LogisticsRequirements LogisticsRequirements { get; }
		
		/// <summary>
		/// Самовывоз
		/// </summary>
		bool IsSelfDelivery { get; }
	}
}
