namespace CloudPaymentsApi.Library.Configs
{
	/// <summary>
	/// Настройки списаний по токену (вложенная секция appsettings "CloudPayments:PaymentByToken")
	/// </summary>
	public class PaymentByTokenOptions
	{
		/// <summary>
		/// Включены ли списания по токену. Выключено по умолчанию - для безопасного отката
		/// </summary>
		public bool Enabled { get; set; }

		/// <summary>
		/// Код валюты (ISO 4217)
		/// </summary>
		public string Currency { get; set; } = "RUB";

		/// <summary>
		/// Описание транзакции по умолчанию
		/// </summary>
		public string DefaultDescription { get; set; } = "Автозаказ Vodovoz";
		
		/// <summary>
		/// Задержка повтора при технической ошибке списания, в секундах
		/// </summary>
		public int TechnicalErrorRetryDelaySeconds { get; set; } = 60;
		
		/// <summary>
		/// Количество повторов при технической ошибке (помимо первой попытки)
		/// </summary>
		public short TechnicalErrorRetryCount { get; set; } = 2;
	}
}
