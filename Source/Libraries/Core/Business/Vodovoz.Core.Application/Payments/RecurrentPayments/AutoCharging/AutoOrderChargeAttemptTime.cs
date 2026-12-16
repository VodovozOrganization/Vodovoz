using System;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Момент одной попытки списания в таймлайне автозаказа:
	/// смещение дня относительно даты доставки (D-2 = за два дня до доставки) и время дня.
	/// </summary>
	public sealed class AutoOrderChargeAttemptTime : IComparable<AutoOrderChargeAttemptTime>
	{
		/// <summary>
		/// Смещение дня относительно даты доставки. D - дата доставки, D-2 = dayOffset -2.
		/// </summary>
		public int DayOffset { get; }

		/// <summary>
		/// Время попытки (часы, минуты).
		/// </summary>
		public TimeSpan TimeOfDay { get; }

		public AutoOrderChargeAttemptTime(int dayOffset, TimeSpan timeOfDay)
		{
			if(timeOfDay < TimeSpan.Zero || timeOfDay >= TimeSpan.FromDays(1))
			{
				throw new ArgumentOutOfRangeException(nameof(timeOfDay), "Время попытки должно быть в пределах суток");
			}

			DayOffset = dayOffset;
			TimeOfDay = timeOfDay;
		}

		/// <summary>
		/// Разрешить конкретный момент попытки по дате доставки.
		/// </summary>
		public DateTime Resolve(DateTime deliveryDate) =>
			deliveryDate.Date.AddDays(DayOffset).Add(TimeOfDay);

		public int CompareTo(AutoOrderChargeAttemptTime other)
		{
			if(other is null)
			{
				return 1;
			}

			var byDay = DayOffset.CompareTo(other.DayOffset);

			return byDay != 0 ? byDay : TimeOfDay.CompareTo(other.TimeOfDay);
		}

		public override string ToString() => $"D{DayOffset:+#;-#;+} {TimeOfDay:hh\\:mm}";
	}
}
