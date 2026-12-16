using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Инициатор попытки рекуррентного списания
	/// </summary>
	public enum PaymentByTokenChargeAttemptInitiator
	{
		/// <summary>
		/// Сервис (автоматическое списание)
		/// </summary>
		[Display(Name = "Сервис")]
		Service,

		/// <summary>
		/// Менеджер (ручное списание)
		/// </summary>
		[Display(Name = "Менеджер")]
		Manager
	}
}
