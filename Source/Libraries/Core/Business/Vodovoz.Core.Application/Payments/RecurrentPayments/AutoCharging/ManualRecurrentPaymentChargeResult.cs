using Vodovoz.Core.Domain.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Результат ручного списания по кнопке "Повторить списание" (ТЗ 5904, п.3.2).
	/// Отказ банка - это тоже успешная операция (результат показывается менеджеру сразу),
	/// ошибка здесь только про недоступность сценария.
	/// </summary>
	public class ManualRecurrentPaymentChargeResult
	{
		/// <summary>
		/// Итог попытки списания.
		/// </summary>
		public RecurrentPaymentChargeOutcome Outcome { get; set; }

		/// <summary>
		/// Идентификатор транзакции CloudPayments при успехе.
		/// </summary>
		public long? TransactionId { get; set; }

		/// <summary>
		/// Код отказа банка-эмитента.
		/// </summary>
		public string DeclineCode { get; set; }

		/// <summary>
		/// Сообщение клиенту по отказу банка-эмитента.
		/// </summary>
		public string DeclineClientMessage { get; set; }

		/// <summary>
		/// Сообщение об ошибке (технический сбой).
		/// </summary>
		public string Message { get; set; }
	}
}
