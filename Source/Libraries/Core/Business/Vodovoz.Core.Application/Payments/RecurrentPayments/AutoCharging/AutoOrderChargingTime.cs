using System;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <summary>
	/// Время для списаний по автозаказам (ТЗ 5904).
	/// Таймлайн попыток и время в журнале попыток считаются в московском времени,
	/// независимо от таймзоны сервера.
	/// </summary>
	public static class AutoOrderChargingTime
	{
		private const string _moscowWindowsTimeZoneId = "Russian Standard Time";
		private const string _moscowTimeZoneId = "Europe/Moscow";

		private static TimeZoneInfo _moscowTimeZone;

		/// <summary>
		/// Текущее время в Москве (UTC+3; с 2014 года московское время не переводится)
		/// </summary>
		public static DateTime MoscowNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ResolveMoscowTimeZone());

		/// <summary>
		/// Текущая дата в Москве
		/// </summary>
		public static DateTime MoscowToday => MoscowNow.Date;

		/// <summary>
		/// Текущее время в указанной таймзоне. Если идентификатор не найден - московское время.
		/// </summary>
		public static DateTime NowIn(string timeZoneId) =>
			TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ResolveTimeZone(timeZoneId));

		/// <summary>
		/// Разрешение таймзоны: сначала указанный идентификатор, затем московские идентификаторы
		/// (Windows и Linux/IANA). Если не найдена ни одна - фиксированное смещение UTC+3.
		/// </summary>
		public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
		{
			var candidates = string.IsNullOrWhiteSpace(timeZoneId)
				? new[] { _moscowWindowsTimeZoneId, _moscowTimeZoneId }
				: new[] { timeZoneId, _moscowWindowsTimeZoneId, _moscowTimeZoneId };

			foreach(var candidate in candidates)
			{
				try
				{
					return TimeZoneInfo.FindSystemTimeZoneById(candidate);
				}
				catch(Exception ex) when(ex is TimeZoneNotFoundException || ex is InvalidTimeZoneException)
				{
					// идентификатор не поддерживается этой платформой или некорректен - пробуем следующий
				}
			}

			return TimeZoneInfo.CreateCustomTimeZone(
				"Moscow (UTC+3)",
				TimeSpan.FromHours(3),
				"Moscow (UTC+3)",
				"Moscow (UTC+3)");
		}

		private static TimeZoneInfo ResolveMoscowTimeZone()
		{
			if(_moscowTimeZone == null)
			{
				_moscowTimeZone = ResolveTimeZone(null);
			}

			return _moscowTimeZone;
		}
	}
}
