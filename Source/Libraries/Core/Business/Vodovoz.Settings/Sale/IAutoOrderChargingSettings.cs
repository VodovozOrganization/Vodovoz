namespace Vodovoz.Settings.Sale
{
	/// <summary>
	/// Настройки автоматического списания средств по автозаказам (ТЗ 5904)
	/// </summary>
	public interface IAutoOrderChargingSettings
	{
		/// <summary>
		/// Включен ли воркер автоматического списания по автозаказам
		/// Ключ настройки: AutoOrderCharging.Enabled
		/// </summary>
		bool IsEnabled { get; }

		/// <summary>
		/// Таймлайн попыток списания относительно даты доставки, например "D-2 11:00,D-2 18:00,D-1 09:00".
		/// D - дата доставки онлайн заказа. Номер попытки = позиция в отсортированном таймлайне (1..N).
		/// Ключ настройки: AutoOrderCharging.AttemptsTimeline
		/// </summary>
		string AttemptsTimeline { get; }

		/// <summary>
		/// Время жизни блокировки ресурса (в секундах) при списании по конкретному онлайн заказу.
		/// Ключ настройки: AutoOrderCharging.ResourceLockTimeoutSeconds
		/// </summary>
		int ResourceLockTimeoutSeconds { get; }
	}
}
