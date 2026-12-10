namespace CloudPaymentsApi.Library.Requests
{
	/// <summary>
	/// Запрос на списание средств по сохранённому токену карты (payments/tokens/charge)
	/// </summary>
	public class CloudPaymentsTokenChargeRequest
	{
		/// <summary>
		/// Конструктор запроса списания по токену
		/// </summary>
		/// <param name="amount">Сумма списания</param>
		/// <param name="currency">Код валюты (ISO 4217)</param>
		/// <param name="accountId">Идентификатор аккаунта плательщика в системе мерчанта</param>
		/// <param name="token">Идентификатор сохранённого токена карты (RecurrentPaymentId)</param>
		/// <param name="invoiceId">Идентификатор счёта (заказа) в системе мерчанта</param>
		/// <param name="description">Описание транзакции</param>
		public CloudPaymentsTokenChargeRequest(
			decimal amount,
			string currency,
			string accountId,
			string token,
			long invoiceId,
			string description)
		{
			Amount = amount;
			Currency = currency;
			AccountId = accountId;
			Token = token;
			InvoiceId = invoiceId;
			Description = description;
		}

		/// <summary>
		/// Сумма списания
		/// </summary>
		public decimal Amount { get; init; }

		/// <summary>
		/// Код валюты (ISO 4217)
		/// </summary>
		public string Currency { get; init; } = "RUB";

		/// <summary>
		/// Идентификатор аккаунта плательщика в системе мерчанта
		/// </summary>
		public string AccountId { get; init; }

		/// <summary>
		/// Идентификатор сохранённого токена карты (RecurrentPaymentId)
		/// </summary>
		public string Token { get; init; }

		/// <summary>
		/// Идентификатор счёта (заказа) в системе мерчанта
		/// </summary>
		public long InvoiceId { get; init; }

		/// <summary>
		/// Описание транзакции
		/// </summary>
		public string Description { get; init; }

		/// <summary>
		/// Код инициатора списания (0 - мерчант)
		/// </summary>
		public int TrInitiatorCode { get; init; }

		/// <summary>
		/// Признак планового списания по подписке (1 - списание по сохранённому токену)
		/// </summary>
		public int PaymentScheduled { get; init; } = 1;

		/// <summary>
		/// Произвольные данные в формате JSON, передаются в CartParameters
		/// </summary>
		public string JsonData { get; init; }

		/// <summary>
		/// Email плательщика
		/// </summary>
		public string Email { get; init; }
	}
}
