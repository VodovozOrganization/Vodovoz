using System;
using System.Collections.Generic;
using System.Linq;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Калькулятор таймлайна попыток списания по автозаказу (ТЗ 5904).
	/// Слот считается израсходованным по ЛЮБОЙ записанной попытке (успех/отказ/техническая ошибка),
	/// а не только по успешному списанию - иначе при повторном проходе коллидирует X-Request-ID в CloudPayments.
	/// </summary>
	public static class AutoOrderChargeTimelineCalculator
	{
		/// <summary>
		/// Построить слоты таймлайна: номер попытки = позиция в отсортированном таймлайне (1..N),
		/// момент = разрешение смещения по дате доставки.
		/// </summary>
		public static IReadOnlyList<AutoOrderChargeSlot> BuildSlots(
			IReadOnlyList<AutoOrderChargeAttemptTime> timeline,
			DateTime deliveryDate)
		{
			if(timeline is null || timeline.Count == 0)
			{
				return Array.Empty<AutoOrderChargeSlot>();
			}

			var slots = new List<AutoOrderChargeSlot>(timeline.Count);

			for(var i = 0; i < timeline.Count; i++)
			{
				slots.Add(new AutoOrderChargeSlot(i + 1, timeline[i].Resolve(deliveryDate)));
			}

			return slots;
		}

		/// <summary>
		/// Получить номер самой ранней просроченной ненаписанной попытки (catch-up: за тик - максимум одна попытка).
		/// </summary>
		/// <param name="slots">Слоты таймлайна заказа.</param>
		/// <param name="attemptedAttemptNumbers">Номера попыток, уже присутствующие в журнале (любой исход).</param>
		/// <param name="nowUtc">Текущий момент времени (в той же временной зоне, что и SlotTime).</param>
		/// <returns>Номер попытки для выполнения или null, если executing-слотов нет.</returns>
		public static int? GetDueAttemptNumber(
			IReadOnlyList<AutoOrderChargeSlot> slots,
			IEnumerable<int> attemptedAttemptNumbers,
			DateTime now)
		{
			if(slots is null || slots.Count == 0)
			{
				return null;
			}

			var due = slots
				.Where(x => x.SlotTime <= now && !(attemptedAttemptNumbers?.Contains(x.AttemptNumber) ?? false))
				.OrderBy(x => x.AttemptNumber)
				.FirstOrDefault();

			return due?.AttemptNumber;
		}
	}
}
