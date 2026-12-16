namespace AutoOrderChargingWorker.Config
{
	public class AutoOrderChargingWorkerOptions
	{
		public const string Path = "AutoOrderChargingWorker";

		/// <summary>
		/// Период опроса в секундах.
		/// </summary>
		public int PollingIntervalSeconds { get; set; } = 60;

		/// <summary>
		/// Максимальное количество заказов-кандидатов за тик.
		/// </summary>
		public int BatchSizePerTick { get; set; } = 50;

		/// <summary>
		/// Временная зона расписания попыток списания (таймлайн задан в локальном времени этой зоны).
		/// </summary>
		public string TimeZoneId { get; set; } = "Russian Standard Time";
	}
}
