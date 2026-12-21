using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.Edo.Bills;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Orders.Documents;
using Vodovoz.Core.Domain.Orders.OrdersWithoutShipment;

namespace Edo.Documents.Services
{
	/// <summary>
	/// Построитель данных счета ЭДО и реквизитов отправки неформализованных документов по текущим данным
	/// </summary>
	public interface IEdoBillDocumentBuilder
	{
		/// <summary>
		/// Строит данные счета или особого счета заказа так, как их печатает форма счета
		/// </summary>
		/// <param name="order">Заказ</param>
		/// <param name="billDocument">Документ заказа: счет или особый счет</param>
		/// <returns>Новые данные счета, не сохраненные в базе</returns>
		EdoBillDocument Build(OrderEntity order, OrderDocumentEntity billDocument);

		/// <summary>
		/// Строит данные счета без отгрузки на долг так, как их печатает форма счета
		/// </summary>
		/// <param name="bill">Счет без отгрузки на долг</param>
		/// <returns>Новые данные счета, не сохраненные в базе</returns>
		EdoBillDocument Build(OrderWithoutShipmentForDebtEntity bill);

		/// <summary>
		/// Строит данные счета без отгрузки на предоплату так, как их печатает форма счета
		/// </summary>
		/// <param name="bill">Счет без отгрузки на предоплату</param>
		/// <returns>Новые данные счета, не сохраненные в базе</returns>
		EdoBillDocument Build(OrderWithoutShipmentForAdvancePaymentEntity bill);

		/// <summary>
		/// Строит данные счета без отгрузки на постоплату так, как их печатает форма счета
		/// </summary>
		/// <param name="bill">Счет без отгрузки на постоплату</param>
		/// <returns>Новые данные счета, не сохраненные в базе</returns>
		EdoBillDocument Build(OrderWithoutShipmentForPaymentEntity bill);

		/// <summary>
		/// Строит реквизиты отправки счета по его данным
		/// </summary>
		/// <param name="billDocument">Данные счета</param>
		/// <param name="client">Клиент счета, получатель документа</param>
		/// <returns>Реквизиты отправки с новыми участниками отправки</returns>
		EdoInformalSendRequisites BuildSendRequisites(EdoBillDocument billDocument, CounterpartyEntity client);

		/// <summary>
		/// Строит реквизиты отправки акта приема-передачи оборудования
		/// </summary>
		/// <param name="order">Заказ</param>
		/// <param name="document">Акт приема-передачи оборудования заказа</param>
		/// <returns>Реквизиты отправки с новыми участниками отправки</returns>
		EdoInformalSendRequisites BuildEquipmentTransferSendRequisites(OrderEntity order, EquipmentTransferDocumentEntity document);
	}
}
