namespace VodovozBusiness.Services.Payments.RecurrentPayments
{
	/// <summary>
	/// Итог попытки рекуррентного списания средств по сохранённому токену
	/// </summary>
	public enum RecurrentPaymentChargeOutcome
	{
		/// <summary>
		/// Списание успешно
		/// </summary>
		Charged,

		/// <summary>
		/// Отказ банка-эмитента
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
