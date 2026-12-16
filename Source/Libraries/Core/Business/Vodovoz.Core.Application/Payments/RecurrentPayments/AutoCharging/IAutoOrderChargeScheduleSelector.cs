using System;
using System.Collections.Generic;
using Vodovoz.Domain.Orders;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Определяет, наступил ли момент очередной попытки автосписания по онлайн заказу автозаказа.
	/// </summary>
	public interface IAutoOrderChargeScheduleSelector
	{
		/// <summary>
		/// Получить номер попытки для выполнения прямо сейчас или null,
		/// если слот не наступил / уже израсходован / нет даты доставки / некорректный таймлайн.
		/// </summary>
		/// <param name="onlineOrder">Онлайн заказ автозаказа.</param>
		/// <param name="attemptedAttemptNumbers">Номера попыток, уже записанные в журнал (любой исход).</param>
		/// <param name="now">Текущий момент времени.</param>
		/// <returns>Номер попытки (1..N) или null.</returns>
		int? GetDueAttemptNumber(OnlineOrder onlineOrder, IEnumerable<int> attemptedAttemptNumbers, DateTime now);

		/// <summary>
		/// Количество попыток в настроенном таймлайне; 0 - если таймлайн некорректный.
		/// </summary>
		int GetTimelineAttemptsCount();
	}
}
