namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Данные рекуррентного платежа для автозаказа
	/// </summary>
	public class TemplatePaymentByTokenData
	{
		/// <summary>
		/// Токен
		/// </summary>
		public string Token { get; set; }

		/// <summary>
		/// ID аккаунта
		/// </summary>
		public string AccountId { get; set; }

		/// <summary>
		/// Последние 4 цифры карты
		/// </summary>
		public string CardLastFour { get; set; }

		/// <summary>
		/// Тип карты
		/// </summary>
		public string CardType { get; set; }
	}
}
