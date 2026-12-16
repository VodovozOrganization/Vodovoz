using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Payments.RecurrentPayments
{
	/// <summary>
	/// Инициатор попытки рекуррентного списания
	/// </summary>
	public enum RecurrentPaymentChargeAttemptInitiator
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
