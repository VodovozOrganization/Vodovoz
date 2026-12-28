namespace Mindbox.CounterpartySender
{
	/// <summary>
	/// Настройки воркера постановки контрагентов в очередь Mindbox
	/// </summary>
	public class CounterpartySenderWorkerOptions
	{
		/// <summary>
		/// Имя секции конфигурации
		/// </summary>
		public const string SectionName = "CounterpartySenderWorker";

		/// <summary>
		/// Задержка между итерациями по умолчанию в секундах
		/// </summary>
		public const int DefaultDelaySeconds = 10;

		/// <summary>
		/// Задержка между итерациями в секундах
		/// </summary>
		public int DelaySeconds { get; set; } = DefaultDelaySeconds;
	}
}
