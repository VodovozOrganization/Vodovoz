using System;

namespace Vodovoz.Settings.Edo
{
	public interface IEdoReceiptSettings
	{
		/// <summary>
		/// Адрес API сервиса ЭДО чеков
		/// </summary>
		string EdoReceiptApiUrl { get; }

		/// <summary>
		/// Максимальное количество кодов ЧЗ в одном чеке
		/// </summary>
		int MaxCodesInReceiptCount { get; }

		/// <summary>
		/// Начало ночной паузы отправки чеков
		/// </summary>
		TimeSpan ReceiptSendPauseStartTime { get; }

		/// <summary>
		/// Окончание ночной паузы отправки чеков
		/// </summary>
		TimeSpan ReceiptSendPauseEndTime { get; }

		/// <summary>
		/// Интервал проверки чеков, зависших в очереди.
		/// </summary>
		TimeSpan ReceiptQueueNotificationWorkerInterval { get; }

		/// <summary>
		/// Минимальное время нахождения чека в очереди, после которого он попадает
		/// в проверку статуса и уведомления о зависших чеках.
		/// </summary>
		TimeSpan ReceiptQueueNotificationMinQueueAge { get; }

		/// <summary>
		/// Глубина выборки чеков по времени попадания в очередь, в днях.
		/// </summary>
		int ReceiptQueueNotificationLookbackDays { get; }
	}
}
