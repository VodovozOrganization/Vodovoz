using System;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Logistics;
using Vodovoz.Domain.Logistic;

namespace Vodovoz.Core.Application.Logistics
{
	public abstract class LogisticsRequirementsHandlerBase
	{
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;

		protected LogisticsRequirementsHandlerBase(
			IUnitOfWorkFactory unitOfWorkFactory
		)
		{
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
		}
		
		public virtual LogisticsRequirements GetLogisticsRequirements(ILogisticsRequirementsSource logisticsSource)
		{
			var counterpartyLogisticsRequirements = new LogisticsRequirements();
			var deliveryPointLogisticsRequirements = new LogisticsRequirements();

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot())
			{
				if(logisticsSource.Counterparty?.LogisticsRequirements?.Id > 0)
				{
					counterpartyLogisticsRequirements =
						unitOfWork.GetById<LogisticsRequirements>(logisticsSource.Counterparty.LogisticsRequirements.Id)
						?? new LogisticsRequirements();
				}

				if(logisticsSource.DeliveryPoint?.LogisticsRequirements?.Id > 0)
				{
					deliveryPointLogisticsRequirements =
						unitOfWork.GetById<LogisticsRequirements>(logisticsSource.DeliveryPoint.LogisticsRequirements.Id)
						?? new LogisticsRequirements();
				}
			}

			var logisticsRequirementsFromCounterpartyAndDeliveryPoint = new LogisticsRequirements
			{
				ForwarderRequired = counterpartyLogisticsRequirements.ForwarderRequired || deliveryPointLogisticsRequirements.ForwarderRequired,
				DocumentsRequired = counterpartyLogisticsRequirements.DocumentsRequired || deliveryPointLogisticsRequirements.DocumentsRequired,
				RussianDriverRequired =
					counterpartyLogisticsRequirements.RussianDriverRequired || deliveryPointLogisticsRequirements.RussianDriverRequired,
				PassRequired = counterpartyLogisticsRequirements.PassRequired || deliveryPointLogisticsRequirements.PassRequired,
				LargusRequired = counterpartyLogisticsRequirements.LargusRequired || deliveryPointLogisticsRequirements.LargusRequired
			};

			if(logisticsSource.LogisticsRequirements != null)
			{
				return new LogisticsRequirements
				{
					ForwarderRequired =
						logisticsRequirementsFromCounterpartyAndDeliveryPoint.ForwarderRequired
						|| logisticsSource.LogisticsRequirements.ForwarderRequired,
					
					DocumentsRequired =
						logisticsRequirementsFromCounterpartyAndDeliveryPoint.DocumentsRequired
						|| logisticsSource.LogisticsRequirements.DocumentsRequired,
					
					RussianDriverRequired =
						logisticsRequirementsFromCounterpartyAndDeliveryPoint.RussianDriverRequired
						|| logisticsSource.LogisticsRequirements.RussianDriverRequired,
					
					PassRequired = logisticsRequirementsFromCounterpartyAndDeliveryPoint.PassRequired
						|| logisticsSource.LogisticsRequirements.PassRequired,
					
					LargusRequired =
						logisticsRequirementsFromCounterpartyAndDeliveryPoint.LargusRequired
						|| logisticsSource.LogisticsRequirements.LargusRequired
				};
			}

			return logisticsRequirementsFromCounterpartyAndDeliveryPoint;
		}
	}
}
