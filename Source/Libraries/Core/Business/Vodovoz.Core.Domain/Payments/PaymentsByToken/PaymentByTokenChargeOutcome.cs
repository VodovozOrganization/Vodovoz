using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Итог попытки списания средств по сохранённому токену
	/// </summary>
	public enum PaymentByTokenChargeOutcome
	{
		/// <summary>
		/// Списание успешно
		/// </summary>
		[Display(Name = "Успешное списание")]
		Charged,

		/// <summary>
		/// Отказ
		/// </summary>
		[Display(Name = "Отказ")]
		Declined,

		/// <summary>
		/// Требуется 3-D Secure аутентификация держателем карты
		/// </summary>
		[Display(Name = "Требуется аутентификация")]
		ThreeDsRequired,

		/// <summary>
		/// Техническая ошибка (сервис недоступен, таймаут и т.п.)
		/// </summary>
		[Display(Name = "Техническая ошибка")]
		TechnicalError
	}
}
