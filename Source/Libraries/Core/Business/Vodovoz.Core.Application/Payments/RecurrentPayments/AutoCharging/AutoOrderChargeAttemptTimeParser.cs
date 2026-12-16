using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Парсер таймлайна попыток списания из настройки вида "D-2 11:00,D-2 18:00,D-1 09:00".
	/// </summary>
	public static class AutoOrderChargeAttemptTimeParser
	{
		private const string DayOffsetPrefix = "D";

		private const string TimeFormat = "HH:mm";

		/// <summary>
		/// Распарсить таймлайн и вернуть попытки, отсортированные по возрастанию момента списания.
		/// </summary>
		/// <exception cref="FormatException">Строка таймлайна синтаксически некорректна.</exception>
		public static IReadOnlyList<AutoOrderChargeAttemptTime> Parse(string timeline)
		{
			if(string.IsNullOrWhiteSpace(timeline))
			{
				throw new FormatException("Таймлайн попыток списания не задан");
			}

			var result = new List<AutoOrderChargeAttemptTime>();

			foreach(var rawPart in timeline.Split(new []{','}, StringSplitOptions.RemoveEmptyEntries))
			{
				var part = rawPart.Trim();

				if(part.Length == 0)
				{
					continue;
				}

				result.Add(ParseSingle(part));
			}

			if(result.Count == 0)
			{
				throw new FormatException($"Таймлайн попыток списания не содержит ни одной попытки: '{timeline}'");
			}

			var distinct = result
				.Distinct()
				.OrderBy(x => x, new AutoOrderChargeAttemptTimeComparer())
				.ToList();

			return distinct;
		}

		private static AutoOrderChargeAttemptTime ParseSingle(string part)
		{
			var separatorIndex = part.IndexOf(' ');

			if(separatorIndex <= 0 || separatorIndex == part.Length - 1)
			{
				throw new FormatException(
					$"Некорректный элемент таймлайна попыток списания: '{part}'. Ожидаемый формат: D-2 11:00");
			}

			var dayPart = part.Substring(0, separatorIndex).Trim();
			var timePart = part.Substring(separatorIndex + 1).Trim();

			if(!dayPart.StartsWith(DayOffsetPrefix, StringComparison.OrdinalIgnoreCase)
				|| !int.TryParse(dayPart.Substring(1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var dayOffset))
			{
				throw new FormatException(
					$"Некорректное смещение дня в таймлайне попыток списания: '{dayPart}'. Ожидаемый формат: D-2");
			}

			if(!TimeSpan.TryParseExact(
					timePart,
					TimeFormat,
					CultureInfo.InvariantCulture,
					TimeSpanStyles.None,
					out var timeOfDay))
			{
				throw new FormatException(
					$"Некорректное время в таймлайне попыток списания: '{timePart}'. Ожидаемый формат: 11:00");
			}

			return new AutoOrderChargeAttemptTime(dayOffset, timeOfDay);
		}

		private sealed class AutoOrderChargeAttemptTimeComparer : IComparer<AutoOrderChargeAttemptTime>
		{
			public int Compare(AutoOrderChargeAttemptTime x, AutoOrderChargeAttemptTime y) => x.CompareTo(y);
		}
	}
}
