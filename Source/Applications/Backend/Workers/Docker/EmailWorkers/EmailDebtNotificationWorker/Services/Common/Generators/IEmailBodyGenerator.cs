using System;
using System.Collections.Generic;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Orders.OrdersWithoutShipment;

namespace EmailDebtNotificationWorker.Services.Common.Generators
{
	public interface IEmailBodyGenerator
	{
		/// <summary>
		/// Создает и возращает тело письма с претензией
		/// </summary>
		/// <param name="client">Клиент</param>
		/// <param name="contract">Контракт</param>
		/// <param name="debt">Долг клиента</param>
		/// <param name="unsubscribeUrl">Ссылка для отписки</param>
		/// <param name="isPaymentRedirected">Добавлять ли просьбу оплатить задолженность в пользу другой организации</param>
		/// <returns>Тело письма с претензией</returns>
		string GenerateClaimEmailBody(
			Counterparty client,
			CounterpartyContract contract,
			decimal debt,
			string unsubscribeUrl,
			bool isPaymentRedirected = false);

		/// <summary>
		/// Создает и возвращает тело информационного письма с задолженностью
		/// </summary>
		/// <param name="client">Клиент</param>
		/// <param name="ordersWithDebt">Коллекция пар заказов с долгом</param>
		/// <param name="documentNumbersDict">Словарь с номерами документов</param>
		/// <param name="unsubscribeUrl">Ссылка для отписки</param>
		/// <param name="isPaymentRedirected">Добавлять ли просьбу оплатить задолженность в пользу другой организации</param>
		/// <param name="useNewContactEmail">Указывать ли в подписи новую электронную почту</param>
		/// <returns>Тело информационного письма с задолженностью</returns>
		string GenerateDebtEmailBody(
			Counterparty client,
			IList<(Order Order, decimal Debt)> ordersWithDebt,
			Dictionary<int, string> documentNumbersDict,
			string unsubscribeUrl,
			bool isPaymentRedirected = false,
			bool useNewContactEmail = false);

		/// <summary>
		/// Создает и возвращает тело письма о закрытии поставок
		/// </summary>
		/// <param name="debt">Долг клиента</param>
		/// <param name="DaysBeforeClosingDeliveries">Количество до закрытия поставок</param>
		/// <param name="unsubscribeUrl">Ссылка для отписки</param>
		/// <param name="isPaymentRedirected">Добавлять ли просьбу оплатить задолженность в пользу другой организации</param>
		/// <returns>Тело письма о закрытии поставок</returns>
		string GenerateClosingDeliveriesEmailBody(
			decimal debt,
			int daysBeforeClosingDeliveries,
			string unsubscribeUrl,
			bool isPaymentRedirected = false);

		/// <summary>
		/// Создает и возвращает тело письма с напоминанием о необходимости принять УПД
		/// </summary>
		/// <param name="timedOutDocFlowGrouppedNode">Сгрппированная информация ко клиентам, по которым есть непринятый УПД в ЭДO</param>
		/// <returns>Тело письма с напоминанием о необходимости принятия УПД</returns>
		string GenerateReminderToAcceptUpdEmailBody(TimedOutDocFlowGrouppedNode timedOutDocFlowGrouppedNode);

		/// <summary>
		/// Создает и возвращает тело письма-напоминания об оплате по заказу сети или тендерного клиента
		/// </summary>
		/// <param name="contractNumber">Номер договора</param>
		/// <param name="orderId">Номер заказа</param>
		/// <param name="estimatedPaymentDate">Расчётная дата платежа</param>
		/// <param name="contactPhone">Контактный телефон</param>
		/// <param name="senderEmail">Адрес электронной почты отправителя</param>
		/// <param name="unsubscribeUrl">Ссылка для отписки</param>
		/// <param name="isPaymentRedirected">Добавлять ли просьбу оплатить задолженность в пользу другой организации</param>
		/// <returns>Тело письма-напоминания об оплате</returns>
		string GenerateChainStoreDelayLetterBody(
			string contractNumber,
			int orderId,
			DateTime estimatedPaymentDate,
			string contactPhone,
			string senderEmail,
			string unsubscribeUrl,
			bool isPaymentRedirected = false);
	}
}
