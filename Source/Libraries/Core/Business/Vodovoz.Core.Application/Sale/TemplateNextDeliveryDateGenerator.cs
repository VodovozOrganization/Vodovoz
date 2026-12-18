using System;
using System.Collections.Generic;
using DateTimeHelpers;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Settings.Sale;
using VodovozBusiness.Errors.Sale;
using VodovozBusiness.Services.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class TemplateNextDeliveryDateGenerator : ITemplateNextDeliveryDateGenerator
	{
		private readonly IOnlineOrderTemplateSettings _templateSettings;
		private readonly IDeliveryScheduleChecker _deliveryScheduleChecker;

		public TemplateNextDeliveryDateGenerator(
			IOnlineOrderTemplateSettings templateSettings,
			IDeliveryScheduleChecker deliveryScheduleChecker
			)
		{
			_templateSettings = templateSettings ?? throw new ArgumentNullException(nameof(templateSettings));
			_deliveryScheduleChecker = deliveryScheduleChecker ?? throw new ArgumentNullException(nameof(deliveryScheduleChecker));
		}

		public DateTime GetNextDeliveryDate(
			TemplateDeliveryScheduleType scheduleType,
			DateTime? firstDateTime,
			int? repeatEveryWeeks,
			int? dayOfMonth
		)
		{
			if(scheduleType == TemplateDeliveryScheduleType.Monthly)
			{
				var nextDate = GetNearestMonthlyDeliveryDate(DateTime.Today, dayOfMonth.Value);
				return nextDate;
			}
			
			return GetNearestWeeklyDeliveryDate(firstDateTime.Value, repeatEveryWeeks.Value);
		}
		
		public IReadOnlyList<DateTime> GetTemplateNextDeliveryDates(
			TemplateDeliveryScheduleType scheduleType,
			DateTime? firstDateTime,
			int? repeatEveryWeeks,
			int? dayOfMonth
		)
		{
			var startDate = GetNextDeliveryDate(scheduleType, firstDateTime, repeatEveryWeeks, dayOfMonth);
			var countDates = _templateSettings.GetNumberNextDeliveriesToDisplay;
			
			if(scheduleType == TemplateDeliveryScheduleType.Monthly)
			{
				return GenerateMonthlyNextDeliveryDates(
					dayOfMonth.Value,
					startDate,
					countDates
					);
			}
			
			return GenerateWeeklyNextDeliveryDates(
				repeatEveryWeeks.Value,
				startDate,
				countDates
				);
		}

		public IReadOnlyList<DateTime> GetTemplateNextDeliveryDates(
			DateTime firstDateTime,
			int repeatEveryWeeks
			)
		{
			var countDates = _templateSettings.GetNumberNextDeliveriesToDisplay;
			var startDate = GetNearestWeeklyDeliveryDate(firstDateTime, repeatEveryWeeks);
			return GenerateWeeklyNextDeliveryDates(repeatEveryWeeks, startDate, countDates);
		}

		public IReadOnlyList<DateTime> GetTemplateNextDeliveryDates(int dayOfMonth)
		{
			var firstDate = GetNearestMonthlyDeliveryDate(DateTime.Today, dayOfMonth);
			var dates = GenerateMonthlyNextDeliveryDates(
				dayOfMonth,
				firstDate,
				_templateSettings.GetNumberNextDeliveriesToDisplay
				);

			return dates;
		}

		public Result<IReadOnlyList<DateTime>> GetDatesForResumeTemplate(
			IUnitOfWork uow,
			DayOfWeek dayOfWeek,
			DateTime requestTime,
			int deliveryPointId,
			int deliveryScheduleId
			)
		{
			var countDates = _templateSettings.GetNumberNextDeliveriesToDisplayByWeekly;
			var dates = new List<DateTime>();
			var startDateResult = GetNearestDeliveryDate(uow, dayOfWeek, requestTime, deliveryPointId, deliveryScheduleId);

			if(startDateResult.IsFailure)
			{
				return Result.Failure<IReadOnlyList<DateTime>>(startDateResult.Errors);
			}

			var startDate = startDateResult.Value;
			
			for(var i = 0; i < countDates; i++)
			{
				var date = startDate.AddWeeks(i);
				dates.Add(date);
			}
			
			return Result.Success<IReadOnlyList<DateTime>>(dates);
		}

		public Result<IReadOnlyList<DateTime>> GetDatesForResumeTemplate(
			IUnitOfWork uow,
			int dayOfMonth,
			DateTime requestTime,
			int deliveryPointId,
			int deliveryScheduleId
			)
		{
			var countDates = _templateSettings.GetNumberNextDeliveriesToDisplayByMonthly;
			var firstDate = GetNearestDeliveryDate(dayOfMonth, requestTime);

			if(!_deliveryScheduleChecker.IsDeliveryIntervalAvailable(uow, firstDate.DayOfWeek, deliveryPointId, deliveryScheduleId))
			{
				return Result.Failure<IReadOnlyList<DateTime>>(
					OnlineOrderTemplateApiErrors.OrderTemplateIntervalUnavailable);
			}
			
			return Result.Success(GenerateMonthlyNextDeliveryDates(dayOfMonth, firstDate, countDates));
		}

		private DateTime GetNearestWeeklyDeliveryDate(DateTime firstDateTime, int repeatEveryWeeks)
		{
			if(firstDateTime >= DateTime.Today)
			{
				return firstDateTime;
			}
			
			var differenceDays = (DateTime.Today - firstDateTime).Days;
			var frequency = DateTimeExtensions.DaysInWeek() * repeatEveryWeeks;
			var multiplier = (int)Math.Ceiling(differenceDays / (decimal)frequency);
			
			return firstDateTime.AddDays(multiplier * frequency);
		}
		
		private Result<DateTime> GetNearestDeliveryDate(
			IUnitOfWork uow,
			DayOfWeek templateWeekDay,
			DateTime requestTime,
			int deliveryPointId,
			int deliveryScheduleId
			)
		{
			var today = DateTime.Today;

			var possibleDate = today.AddDays(
				requestTime.TimeOfDay < TimeSpan.FromHours(11)
					? _templateSettings.GetAddDaysToDeliveryDateBefore11Hours
					: _templateSettings.GetAddDaysToDeliveryDateAfter11Hours
				);

			var possibleDay = possibleDate.DayOfWeek;
			DateTime foundDate;

			if(possibleDay <= templateWeekDay)
			{
				var addDays = templateWeekDay - possibleDay;
				foundDate = possibleDate.AddDays(addDays);
			}
			else
			{
				foundDate = possibleDate.AddDays(DateTimeExtensions.DaysInWeek() - (int)possibleDay + (int)templateWeekDay);
			}

			return _deliveryScheduleChecker.IsDeliveryIntervalAvailable(uow, templateWeekDay, deliveryPointId, deliveryScheduleId)
				? Result.Success(foundDate)
				: Result.Failure<DateTime>(OnlineOrderTemplateApiErrors.OrderTemplateIntervalUnavailable);
		}
		
		private DateTime GetNearestMonthlyDeliveryDate(DateTime fromDate, int dayOfMonth)
		{
			var year = fromDate.Year;
			var month = fromDate.Month;

			if(fromDate.Day >= dayOfMonth)
			{
				UpdateMonthAndYearIfNeeded(ref month, ref year);
			}

			return ResolveMonthlyDate(year, month, dayOfMonth);
		}
		
		private DateTime GetNearestDeliveryDate(
			int dayOfMonth,
			DateTime requestTime
			)
		{
			//учет времени
			//успевает в сборку: при запросе до 11:00 — не раньше сегодня + 2 дня, после 11:00 — сегодня + 3 дня
			var addDays = requestTime.TimeOfDay < TimeSpan.FromHours(11)
				? _templateSettings.GetAddDaysToDeliveryDateBefore11Hours
				: _templateSettings.GetAddDaysToDeliveryDateAfter11Hours;
			
			var startDate = DateTime.Today.AddDays(addDays);
			var year = startDate.Year;
			var month = startDate.Month;

			if(startDate.Day > dayOfMonth)
			{
				UpdateMonthAndYearIfNeeded(ref month, ref year);
			}

			return ResolveMonthlyDate(year, month, dayOfMonth);
		}
		
		private IReadOnlyList<DateTime> GenerateWeeklyNextDeliveryDates(
			int repeatEveryWeeks,
			DateTime startDate,
			int countDates
		)
		{
			var dates = new List<DateTime>();
			
			for(var i = 0; i < countDates; i++)
			{
				var date = startDate.AddWeeks(i * repeatEveryWeeks);
				dates.Add(date);
			}
			
			return dates;
		}
		
		private IReadOnlyList<DateTime> GenerateMonthlyNextDeliveryDates(
			int dayOfMonth,
			DateTime firstDate,
			int countDates
		)
		{
			var dates = new List<DateTime>{ firstDate };
			var month = firstDate.Month;
			var year = firstDate.Year;
			
			// firstDate может быть сдвинутой датой (1-е число). Если в этом месяце есть
			// dayOfMonth — добавляем и собственный слот месяца
			if(dayOfMonth > 1
				&& firstDate.Day == 1
				&& DateTime.DaysInMonth(year, month) >= dayOfMonth)
			{
				dates.Add(new DateTime(year, month, dayOfMonth));
			}

			for(var i = dates.Count; i < countDates; i++)
			{
				UpdateMonthAndYearIfNeeded(ref month, ref year);
				dates.Add(ResolveMonthlyDate(year, month, dayOfMonth));
			}

			return dates;
		}
		
		/// <summary>
		/// Единственное место, где строится дата по «dayOfMonth».
		/// Если в месяце нет такого числа — сдвиг вправо на 1-е число следующего месяца
		/// (ТЗ: «31.11» → «01.12»). Год переносится в обеих ветках.
		/// </summary>
		private static DateTime ResolveMonthlyDate(int year, int month, int dayOfMonth)
		{
			if(DateTime.DaysInMonth(year, month) >= dayOfMonth)
			{
				return new DateTime(year, month, dayOfMonth);
			}
			
			if(month == 12)
			{
				return new DateTime(year + 1, 1, 1);
			}
			
			return new DateTime(year, month + 1, 1);
		}
		
		private void UpdateMonthAndYearIfNeeded(ref int month, ref int year)
		{
			if(month == 12)
			{
				month = 1;
				year++;
			}
			else
			{
				month++;
			}
		}
	}
}
