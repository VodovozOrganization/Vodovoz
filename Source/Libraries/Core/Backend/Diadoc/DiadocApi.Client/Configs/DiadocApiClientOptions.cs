namespace DiadocApi.Client.Configs
{
	/// <summary>
	/// Настройки клиента DiadocApi
	/// </summary>
	public class DiadocApiClientOptions
	{
		public const string Path = "DiadocApiClient";

		/// <summary>
		/// Базовый адрес сервиса DiadocApi
		/// </summary>
		public string BaseAddress { get; set; }
	}
}
