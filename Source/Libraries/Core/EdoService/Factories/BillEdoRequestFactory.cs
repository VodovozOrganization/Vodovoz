using System;
using System.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;
using VodovozBusiness.Controllers;

namespace EdoService.Library.Factories
{
	/// <summary>
	/// Создает неформализованные заявки на отправку счетов
	/// </summary>
	public class BillEdoRequestFactory : IBillEdoRequestFactory
	{
		private readonly ICounterpartyEdoAccountController _edoAccountController;

		/// <summary>
		/// Создает фабрику заявок на отправку счетов
		/// </summary>
		/// <param name="edoAccountController">Контроллер согласия клиента на ЭДО</param>
		public BillEdoRequestFactory(ICounterpartyEdoAccountController edoAccountController)
		{
			_edoAccountController = edoAccountController ?? throw new ArgumentNullException(nameof(edoAccountController));
		}

		/// <inheritdoc/>
		public InformalEdoRequest Create(IUnitOfWork uow, Order order, OrderDocumentType type)
		{
			if(order == null)
			{
				throw new ArgumentNullException(nameof(order));
			}

			if(type != OrderDocumentType.Bill && type != OrderDocumentType.SpecialBill)
			{
				throw new ArgumentException("Требуется обычный или особый счет", nameof(type));
			}

			var document = order.OrderDocuments.FirstOrDefault(x => x.Type == type && x.Order.Id == order.Id)
				?? throw new InvalidOperationException("В заказе отсутствует выбранный счет");
			if(order.Id == 0 || document.Id == 0)
			{
				throw new InvalidOperationException("Перед созданием заявки необходимо сохранить заказ и счет");
			}

			ValidateConsent(order.Client, order.Contract.Organization.Id);
			var request = CreateRequest(uow, type, document.Id);
			request.Order = order;
			request.Author = order.Author;
			return request;
		}

		/// <inheritdoc/>
		public InformalEdoRequest Create(IUnitOfWork uow, IOrderWithoutShipment bill)
		{
			if(bill == null)
			{
				throw new ArgumentNullException(nameof(bill));
			}

			OrderDocumentType type;
			int billId;
			switch(bill)
			{
				case OrderWithoutShipmentForDebt debt:
					type = OrderDocumentType.BillWSForDebt;
					billId = debt.Id;
					break;
				case OrderWithoutShipmentForAdvancePayment advancePayment:
					type = OrderDocumentType.BillWSForAdvancePayment;
					billId = advancePayment.Id;
					break;
				case OrderWithoutShipmentForPayment payment:
					type = OrderDocumentType.BillWSForPayment;
					billId = payment.Id;
					break;
				default:
					throw new ArgumentException("Неизвестный тип счета без отгрузки", nameof(bill));
			}

			if(billId == 0)
			{
				throw new InvalidOperationException("Перед созданием заявки необходимо сохранить счет");
			}

			ValidateConsent(bill.Client, bill.Organization.Id);
			var request = CreateRequest(uow, type, billId);
			request.Author = bill.Author;
			return request;
		}

		/// <summary>
		/// Создает заявку на отправку сохраненного счета без проверки согласия клиента
		/// </summary>
		/// <param name="uow">Единица работы, в которой сохраняется заявка</param>
		/// <param name="type">Тип счета</param>
		/// <param name="sourceDocumentId">Идентификатор сохраненного счета</param>
		/// <param name="order">Заказ для обычного или особого счета</param>
		/// <returns>Новая заявка со ссылкой на счет</returns>
		public static InformalEdoRequest CreatePending(
			IUnitOfWork uow, OrderDocumentType type, int sourceDocumentId, OrderEntity order = null)
		{
			if(sourceDocumentId <= 0)
			{
				throw new ArgumentException("Перед отправкой необходимо сохранить счет", nameof(sourceDocumentId));
			}

			var request = CreateRequest(uow, type, sourceDocumentId);
			request.Order = order;
			return request;
		}

		private static InformalEdoRequest CreateRequest(IUnitOfWork uow, OrderDocumentType type, int sourceDocumentId)
		{
			InformalEdoRequest request;
			switch(type)
			{
				case OrderDocumentType.Bill:
				case OrderDocumentType.SpecialBill:
					request = new OrderDocumentInformalEdoRequest
					{
						OrderDocument = uow.Session.Load<OrderDocumentEntity>(sourceDocumentId)
					};
					break;
				case OrderDocumentType.BillWSForDebt:
					request = new BillWithoutShipmentForDebtEdoRequest
					{
						OrderWithoutShipmentForDebt = uow.Session.Load<OrderWithoutShipmentForDebtEntity>(sourceDocumentId)
					};
					break;
				case OrderDocumentType.BillWSForAdvancePayment:
					request = new BillWithoutShipmentForAdvancePaymentEdoRequest
					{
						OrderWithoutShipmentForAdvancePayment =
							uow.Session.Load<OrderWithoutShipmentForAdvancePaymentEntity>(sourceDocumentId)
					};
					break;
				case OrderDocumentType.BillWSForPayment:
					request = new BillWithoutShipmentForPaymentEdoRequest
					{
						OrderWithoutShipmentForPayment = uow.Session.Load<OrderWithoutShipmentForPaymentEntity>(sourceDocumentId)
					};
					break;
				default:
					throw new ArgumentException("Требуется счет заказа или счет без отгрузки", nameof(type));
			}

			request.LegacyOrderDocumentType = type;
			request.LegacySourceDocumentId = sourceDocumentId;
			return request;
		}

		private void ValidateConsent(Counterparty client, int organizationId)
		{
			var account = _edoAccountController.GetDefaultCounterpartyEdoAccountByOrganizationId(client, organizationId);
			if(account == null || account.ConsentForEdoStatus != ConsentForEdoStatus.Agree
				|| string.IsNullOrWhiteSpace(account.PersonalAccountIdInEdo))
			{
				throw new InvalidOperationException("У клиента отсутствует согласие на ЭДО или номер кабинета по организации счета");
			}
		}
	}
}
