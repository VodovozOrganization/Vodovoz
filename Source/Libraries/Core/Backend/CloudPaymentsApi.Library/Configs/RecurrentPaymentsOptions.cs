namespace CloudPaymentsApi.Library.Configs
{
	/// <summary>
	/// Настройки рекуррентных списаний (секция appsettings "RecurrentPayments")
	/// </summary>
	public class RecurrentPaymentsOptions
	{
		public const string SectionName = "RecurrentPayments";

		/// <summary>
		/// Включены ли рекуррентные списания. Выключено по умолчанию - для безопасного отката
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
	}
}
