namespace Vodovoz.Settings.Database.Mindbox
{
	/// <summary>
	/// Настройки клиента Mindbox из конфигурации приложения
	/// </summary>
	public class MindboxOptions
	{
		/// <summary>
		/// Имя секции конфигурации
		/// </summary>
		public const string SectionName = "Mindbox";

		/// <summary>
		/// Секретный ключ для доступа к API Mindbox. Обязательная настройка
		/// </summary>
		public string SecretKey { get; set; }
	}
}
