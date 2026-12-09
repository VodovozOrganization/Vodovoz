using System;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;

namespace EdoService.Library.Factories
{
	/// <summary>
	/// Создает неформализованные заявки на отправку счетов и документов заказа.
	/// </summary>
	public static class BillEdoRequestFactory
	{
		/// <summary>
		/// Создает заявку, которая ссылается на отправляемый документ.
		/// </summary>
		/// <param name="type">Тип документа заказа.</param>
		/// <param name="sourceDocumentId">Идентификатор сохраненного документа.</param>
		/// <param name="order">Заказ, если документ относится к заказу.</param>
		/// <returns>Новая заявка без снимка документа.</returns>
		public static InformalEdoRequest CreatePending(
			OrderDocumentType type,
			int sourceDocumentId,
			OrderEntity order = null)
		{
			if(sourceDocumentId <= 0)
			{
				throw new ArgumentException("Перед отправкой необходимо сохранить документ", nameof(sourceDocumentId));
			}

			InformalEdoRequest request;
			switch(type)
			{
				case OrderDocumentType.BillWSForDebt:
					request = new BillWithoutShipmentForDebtEdoRequest();
					break;
				case OrderDocumentType.BillWSForAdvancePayment:
					request = new BillWithoutShipmentForAdvancePaymentEdoRequest();
					break;
				case OrderDocumentType.BillWSForPayment:
					request = new BillWithoutShipmentForPaymentEdoRequest();
					break;
				case OrderDocumentType.Bill:
				case OrderDocumentType.SpecialBill:
				case OrderDocumentType.EquipmentTransfer:
					request = new OrderDocumentEdoRequest();
					break;
				default:
					throw new ArgumentException(
						$"Тип документа {type} не поддерживается для неформализованной заявки ЭДО",
						nameof(type));
			}

			request.SourceDocumentId = sourceDocumentId;
			request.OrderDocumentType = type;
			request.Order = order;
			return request;
		}
	}
}
