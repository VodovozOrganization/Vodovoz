using QS.DomainModel.UoW;
using System;
using System.Linq;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Order = Vodovoz.Domain.Orders.Order;

namespace EdoService.Library.Factories
{
	/// <summary>
	/// Фабрика для создания неформализованной заявки ЭДО для акта приёма-передачи оборудования
	/// </summary>
	public class EquipmentTransferEdoRequestFactory : IInformalEdoRequestFactory
	{
		/// <inheritdoc/>
		public bool CanCreateFor(OrderDocumentType type) => type == OrderDocumentType.EquipmentTransfer;

		/// <inheritdoc/>
		public InformalEdoRequest Create(IUnitOfWork uow, Order order)
		{
			var document = order.OrderDocuments.FirstOrDefault(x =>
				x.Type == OrderDocumentType.EquipmentTransfer && x.Order.Id == order.Id)
				?? throw new InvalidOperationException("В заказе отсутствует акт приёма-передачи оборудования");

			return new OrderDocumentInformalEdoRequest
			{
				Order = order,
				OrderDocument = uow.Session.Load<OrderDocumentEntity>(document.Id),
				LegacyOrderDocumentType = OrderDocumentType.EquipmentTransfer,
				LegacySourceDocumentId = document.Id
			};
		}
	}
}
