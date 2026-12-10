using System;

namespace CloudPaymentsApi.Library.Requests
{
	/// <summary>
	/// Запрос на поиск платежа в CloudPayments (v2/payments/find)
	/// </summary>
	public class CloudPaymentsFindPaymentRequest
	{
		/// <summary>
		/// Идентификатор счёта (заказа) в системе мерчанта
		/// </summary>
		public long? InvoiceId { get; set; }

		/// <summary>
		/// Идентификатор аккаунта плательщика в системе мерчанта
		/// </summary>
		public string AccountId { get; set; }

		/// <summary>
		/// Начало периода поиска
		/// </summary>
		public DateTime? From { get; set; }

		/// <summary>
		/// Конец периода поиска
		/// </summary>
		public DateTime? To { get; set; }
	}
}
