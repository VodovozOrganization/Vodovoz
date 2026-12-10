namespace Vodovoz.Core.Domain.Payments.RecurrentPayments
{
	/// <summary>
	/// Коды инцидентов привязки рекуррентного платежа
	/// </summary>
	public enum RecurrentPaymentBindingFailureCode
	{
		/// <summary>
		/// AccountId из запроса не совпадает с внешним идентификатором контрагента шаблона
		/// </summary>
		AccountIdMismatch = 1
	}
}
