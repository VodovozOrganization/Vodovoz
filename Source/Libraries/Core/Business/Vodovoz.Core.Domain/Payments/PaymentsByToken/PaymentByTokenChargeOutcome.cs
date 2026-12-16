namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Итог попытки рекуррентного списания средств по сохранённому токену
	/// </summary>
	public enum PaymentByTokenChargeOutcome
	{
		/// <summary>
		/// Списание успешно
		/// </summary>
		Charged,

		/// <summary>
		/// Отказ
		/// </summary>
		Declined,

		/// <summary>
		/// Требуется 3-D Secure аутентификация держателем карты
		/// </summary>
		ThreeDsRequired,

		/// <summary>
		/// Техническая ошибка (сервис недоступен, таймаут и т.п.)
		/// </summary>
		TechnicalError
	}
}
