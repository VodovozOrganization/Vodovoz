namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Коды инцидентов привязки платежа по токену
	/// </summary>
	public enum PaymentByTokenBindingFailureCode
	{
		/// <summary>
		/// AccountId из запроса не совпадает с внешним идентификатором контрагента шаблона
		/// </summary>
		AccountIdMismatch = 1
	}
}
