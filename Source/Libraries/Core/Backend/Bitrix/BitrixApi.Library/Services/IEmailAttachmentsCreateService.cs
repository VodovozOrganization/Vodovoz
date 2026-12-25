using Mailjet.Api.Abstractions;
using System;
using System.Collections.Generic;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;
using Vodovoz.Reports.Editing;

namespace BitrixApi.Library.Services
{
	/// <summary>
	/// Сервис для создания вложений писем
	/// </summary>
	public interface IEmailAttachmentsCreateService
	{
		/// <summary>
		/// Создает вложения для письма актом сверки
		/// </summary>
		/// <param name="counterpartyId">Id контрагента</param>
		/// <param name="organizationId">Id организации</param>
		/// <returns>Вложения с файлами</returns>
		IEnumerable<EmailAttachment> CreateRevisionAttachments(int counterpartyId, int organizationId, DateTime? startDate = null, DateTime? endDate = null);
		/// <summary>
		/// Создает вложения для письма со счетами по заказам
		/// </summary>
		/// <param name="counterpartyId">Id контрагента</param>
		/// <param name="organizationId">Id организации</param>
		/// <param name="orderIds">Список Id заказов</param>
		/// <param name="reportModifier">Модификатор формы счета, null - форма без изменений</param>
		/// <returns>Вложения с файлами</returns>
		IEnumerable<EmailAttachment> CreateOrdersBillsAttachments(
			int counterpartyId,
			int organizationId,
			IEnumerable<int> orderIds,
			IReportModifier reportModifier = null);
		/// <summary>
		/// Создает вложения для письма с общим счетом по заказам
		/// </summary>
		/// <param name="counterpartyId">Id контрагента</param>
		/// <param name="organizationId">Id организации</param>
		/// <param name="orderIds">Список Id заказов</param>
		/// <returns>Вложения с файлами</returns>
		IEnumerable<EmailAttachment> CreateGeneralBillAttachments(int counterpartyId, int organizationId, IEnumerable<int> orderIds);

		/// <summary>
		/// Создает вложения для письма с претензией по задолженности (Letter of claim)
		/// </summary>
		/// <param name="organizationId">Id организации</param>
		/// <param name="clientId">Id клиента</param>
		/// <param name="debtSumFormatted">Сумма задолженности в формате строки</param>
		/// <param name="hideSignature">Флаг скрытия подписи</param>
		/// <param name="isPaymentRedirected">Флаг оплаты задолженности в пользу другой организации</param>
		/// <returns>Вложения с файлами</returns>
		IEnumerable<EmailAttachment> CreateLetterOfClaimAttachments(
			int organizationId,
			int clientId,
			string debtSumFormatted,
			bool hideSignature = false,
			bool isPaymentRedirected = false);

		/// <summary>
		/// Создаёт вложение для письма с уведомлением о перечислении денежных средств
		/// </summary>
		/// <param name="organizationId">Id организации, перед которой задолженность</param>
		/// <param name="organizationVersionId">Id версии этой организации</param>
		/// <param name="clientId">Id клиента</param>
		/// <param name="payeeAccountId">Id расчётного счёта для оплаты</param>
		/// <param name="noticeDate">Дата уведомления</param>
		/// <param name="debtLines">Строки с суммой задолженности и перечнем документов</param>
		/// <returns>Вложения с файлами</returns>
		IEnumerable<EmailAttachment> CreateDebtTransferNoticeAttachments(
			int organizationId,
			int organizationVersionId,
			int clientId,
			int payeeAccountId,
			DateTime noticeDate,
			IEnumerable<string> debtLines);

		/// <summary>
		/// Создаёт вложение для письма со счётом без отгрузки на долг
		/// </summary>
		/// <param name="orderWithoutShipmentForDebt">Счёт без отгрузки на долг</param>
		/// <returns>Вложения с файлами</returns>
		IEnumerable<EmailAttachment> CreateOrderWithoutShipmentForDebtAttachments(OrderWithoutShipmentForDebt orderWithoutShipmentForDebt);
	}
}
