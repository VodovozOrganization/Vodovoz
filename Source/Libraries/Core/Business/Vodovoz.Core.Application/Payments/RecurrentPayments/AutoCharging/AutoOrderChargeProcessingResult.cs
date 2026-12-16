namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Результат обработки одной попытки автосписания (ТЗ 5904).
	/// </summary>
	public enum AutoOrderChargeProcessingResult
	{
		/// <summary>
		/// Обработка завершена (попал слот и выполнена попытка либо слот не наступил)
		/// </summary>
		Done = 0,

		/// <summary>
		/// Техническая ошибка после последней попытки таймлайна - ошибка уходит в мониторинг
		/// </summary>
		TechnicalErrorAfterLastAttempt = 1
	}
}