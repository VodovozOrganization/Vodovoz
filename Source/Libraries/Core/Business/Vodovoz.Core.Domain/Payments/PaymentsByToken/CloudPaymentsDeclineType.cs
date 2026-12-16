using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Тип отказа CloudPayments
	/// </summary>
	public enum CloudPaymentsDeclineType
	{
		/// <summary>
		/// Мягкий отказ - повторная попытка безопасна, статус шаблона не трогаем
		/// </summary>
		[Display(Name = "Мягкий")]
		Soft,

		/// <summary>
		/// Жесткий отказ - шаблон переводится в PaymentProblem
		/// </summary>
		[Display(Name = "Жесткий")]
		Hard
	}
}
