namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Коды инцидентов привязки рекуррентного платежа
	/// </summary>
	public enum PaymentByTokenBindingFailureCode
	{
		/// <summary>
		/// AccountId из запроса не совпадает с внешним идентификатором контрагента шаблона
		/// </summary>
		AccountIdMismatch = 1
	}
}
