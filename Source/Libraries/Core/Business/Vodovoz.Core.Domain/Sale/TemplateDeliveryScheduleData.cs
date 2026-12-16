using System;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Sale
{
	/// <summary>
	/// Инофрмация по доставке в шаблоне автозаказа
	/// </summary>
	public class TemplateDeliveryScheduleData : PropertyChangedBase
	{
		private TemplateDeliveryScheduleType _deliveryScheduleType;
		private WeekDayName? _weekday;
		private int? _repeatEveryWeeks;
		private DateTime? _firstDeliveryDate;
		private DateTime _nearestDeliveryDate;
		private DateTime _nextDeliveryDate;
		private int? _dayOfMonth;
		private int _deliveryScheduleId;

		protected TemplateDeliveryScheduleData() { }

		protected TemplateDeliveryScheduleData(
			TemplateDeliveryScheduleType scheduleType,
			int deliveryScheduleId,
			WeekDayName? weekday,
			int? repeatEveryWeeks,
			DateTime? firstDeliveryDate,
			DateTime nearestDeliveryDate,
			DateTime nextDeliveryDate,
			int? dayOfMonth
		)
		{
			ScheduleType = scheduleType;
			DeliveryScheduleId = deliveryScheduleId;
			Weekday = weekday;
			RepeatEveryWeeks = repeatEveryWeeks;
			FirstDeliveryDate = firstDeliveryDate;
			NearestDeliveryDate = nearestDeliveryDate;
			NextDeliveryDate = nextDeliveryDate;
			DayOfMonth = dayOfMonth;
			
			CheckInitializedProperties();
		}

		private void CheckInitializedProperties()
		{
			if(ScheduleType == TemplateDeliveryScheduleType.Weekly)
			{
				if(!_weekday.HasValue)
				{
					throw new ArgumentNullException(
						nameof(Weekday),
						"Для недельной периодичности обязательно должен быть заполнен день недели!");
				}
				
				if(!_repeatEveryWeeks.HasValue)
				{
					throw new ArgumentNullException(
						nameof(RepeatEveryWeeks),
						"Для недельной периодичности обязательно должна быть заполнена периодичность!");
				}
				
				if(!_firstDeliveryDate.HasValue)
				{
					throw new ArgumentNullException(
						nameof(FirstDeliveryDate),
						"Для недельной периодичности обязательно должна быть заполнена дата первой поставки!");
				}
			}
			else
			{
				if(!_dayOfMonth.HasValue)
				{
					throw new ArgumentNullException(
						nameof(DayOfMonth),
						"Для месячной периодичности обязательно должно быть заполнено число месяца!");
				}
			}
		}

		public virtual TemplateDeliveryScheduleType ScheduleType
		{
			get => _deliveryScheduleType;
			protected set => SetField(ref _deliveryScheduleType, value);
		}
		
		/// <summary>
		/// День недели
		/// </summary>
		[Display(Name = "День недели")]
		public virtual WeekDayName? Weekday
		{
			get => _weekday;
			protected set => SetField(ref _weekday, value);
		}

		/// <summary>
		/// Повторы через определенное количество недель
		/// Доступно только при недельном типе доставки <see cref="TemplateDeliveryScheduleType.Weekly"/> 
		/// 1 - каждую неделю
		/// 2 - раз в две недели
		/// 3 - раз в три недели и т.д.
		/// </summary>
		public virtual int? RepeatEveryWeeks
		{
			get => _repeatEveryWeeks;
			protected set => SetField(ref _repeatEveryWeeks, value);
		}

		/// <summary>
		/// Дата первой доставки по автозаказу
		/// </summary>
		public virtual DateTime? FirstDeliveryDate
		{
			get => _firstDeliveryDate;
			set => SetField(ref _firstDeliveryDate, value);
		}

		/// <summary>
		/// Ближайшая дата доставки
		/// </summary>
		public virtual DateTime NearestDeliveryDate
		{
			get => _nearestDeliveryDate;
			set => SetField(ref _nearestDeliveryDate, value);
		}
		
		/// <summary>
		/// Следующая дата доставки
		/// </summary>
		public virtual DateTime NextDeliveryDate
		{
			get => _nextDeliveryDate;
			set => SetField(ref _nextDeliveryDate, value);
		}

		/// <summary>
		/// Число месяца
		/// Доступно только при месячном типе доставки <see cref="TemplateDeliveryScheduleType.Monthly"/>
		/// </summary>
		public virtual int? DayOfMonth
		{
			get => _dayOfMonth;
			protected set => SetField(ref _dayOfMonth, value);
		}

		/// <summary>
		/// Идентификатор интервала доставки
		/// </summary>
		public virtual int DeliveryScheduleId
		{
			get => _deliveryScheduleId;
			set => SetField(ref _deliveryScheduleId, value);
		}

		public static TemplateDeliveryScheduleData Create(
			TemplateDeliveryScheduleType scheduleType,
			int deliveryScheduleId,
			WeekDayName? weekday,
			int? repeatEveryWeeks,
			DateTime? firstDeliveryDate,
			DateTime nearestDeliveryDate,
			DateTime nextDeliveryDate,
			int? dayOfMonth) =>
			new TemplateDeliveryScheduleData(
				scheduleType,
				deliveryScheduleId,
				weekday,
				repeatEveryWeeks,
				firstDeliveryDate,
				nearestDeliveryDate,
				nextDeliveryDate,
				dayOfMonth
				);
	}
}
