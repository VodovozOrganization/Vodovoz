using System;

namespace CloudPaymentsApi.Library.Models
{
	/// <summary>
	/// Результат списания средств по токену карты (payments/tokens/charge)
	/// </summary>
	public class CloudPaymentsTokenChargeResult
	{
		/// <summary>
		/// Номер созданной транзакции
		/// </summary>
		public long TransactionId { get; set; }

		/// <summary>
		/// Статус транзакции
		/// </summary>
		public CloudPaymentsTransactionStatus Status { get; set; }

		/// <summary>
		/// Числовой код статуса
		/// </summary>
		public int StatusCode { get; set; }

		/// <summary>
		/// Сумма операции
		/// </summary>
		public decimal Amount { get; set; }

		/// <summary>
		/// Код отказа банка-эмитента (заполняется при отклонении операции)
		/// </summary>
		public string ReasonCode { get; set; }

		/// <summary>
		/// Ссылка на страницу 3-D Secure аутентификации (если требуется подтверждение держателем карты)
		/// </summary>
		public string AcsUrl { get; set; }

		/// <summary>
		/// Идентификатор платежа по токену в CloudPayments
		/// </summary>
		public long? PaymentByTokenId { get; set; }

		/// <summary>
		/// Последние четыре цифры карты
		/// </summary>
		public string CardLastFour { get; set; }

		/// <summary>
		/// Тип карты (Visa, MasterCard, Мир и т.д.)
		/// </summary>
		public string CardType { get; set; }
		
		/// <summary>
		/// Дата и время создания транзакции
		/// </summary>
		public DateTime CreatedDateIso { get; set; }
	}
}
