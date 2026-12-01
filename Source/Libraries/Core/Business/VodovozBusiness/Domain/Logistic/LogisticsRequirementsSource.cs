using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Domain.Client;

namespace Vodovoz.Domain.Logistic
{
	public class LogisticsRequirementsSource : ILogisticsRequirementsSource
	{
		/// <inheritdoc/>
		public Counterparty Counterparty { get; set; }
		
		/// <inheritdoc/>
		public DeliveryPoint DeliveryPoint { get; set; }
		
		/// <inheritdoc/>
		public LogisticsRequirements LogisticsRequirements { get; set; }

		/// <inheritdoc/>
		public bool IsSelfDelivery { get; set; }

		public static ILogisticsRequirementsSource Create(
			Counterparty counterparty,
			DeliveryPoint deliveryPoint,
			LogisticsRequirements logisticsRequirements,
			bool isSelfDelivery
		) => new LogisticsRequirementsSource
		{
			Counterparty = counterparty,
			DeliveryPoint = deliveryPoint,
			LogisticsRequirements = logisticsRequirements,
			IsSelfDelivery = isSelfDelivery
		};
	}
}
