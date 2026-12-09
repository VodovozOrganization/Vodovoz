using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Order = Vodovoz.Domain.Orders.Order;

namespace EdoService.Library.Factories
{
	/// <summary>
	/// Фабрика неформализованной заявки ЭДО для документа заказа
	/// </summary>
	public class EquipmentTransferEdoRequestFactory : IInformalEdoRequestFactory
	{
		public bool CanCreateFor(OrderDocumentType type) => type == OrderDocumentType.EquipmentTransfer;

		public InformalEdoRequest Create(Order order) => new OrderDocumentEdoRequest { Order = order };
	}
}
