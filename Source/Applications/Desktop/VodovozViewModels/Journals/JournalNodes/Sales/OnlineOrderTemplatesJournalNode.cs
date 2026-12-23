using System;
using Core.Infrastructure;
using QS.Project.Journal;
using Vodovoz.Core.Application.Converters;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Sale;

namespace Vodovoz.ViewModels.Journals.JournalNodes.Sales
{
	public class OnlineOrderTemplatesJournalNode : JournalEntityNodeBase
	{
		private string _deliveryDayOrDayOfMonth;
		private string _frequency;

		/// <summary>
		/// Заголовок(для EntityEntry, EntityViewModelEntry)
		/// </summary>
		public override string Title => $"{OnlineOrderTemplate.TemplateTitle} №{Id}";

		/// <summary>
		/// Клиент
		/// </summary>
		public string CounterpartyName { get; set; }

		/// <summary>
		/// Адрес доставки
		/// </summary>
		public string CompiledAddress { get; set; }

		/// <summary>
		/// Телефон для связи
		/// </summary>
		public string ContactPhone { get; set; }

		/// <summary>
		/// Самовывоз
		/// </summary>
		public bool IsSelfDelivery { get; set; }

		/// <summary>
		/// В архиве
		/// </summary>
		public bool IsArchive { get; set; }

		/// <summary>
		/// Форма оплаты
		/// </summary>
		public OnlineOrderPaymentType PaymentType { get; set; }

		/// <summary>
		/// Время доставки
		/// </summary>
		public string DeliveryTime { get; set; }

		/// <summary>
		/// Статус шаблона
		/// </summary>
		public OnlineOrderTemplateStatus Status { get; set; }

		/// <summary>
		/// День недели. При недельном интервале повторений
		/// </summary>
		public WeekDayName? Weekday { get; set; }

		/// <summary>
		/// Недельная периодичность.
		/// 1 - раз в неделю
		/// 2 - раз в две недели
		/// 3 - раз в три недели и т.д.
		/// </summary>
		public int? RepeatEveryWeeks { get; set; }

		/// <summary>
		/// Номер последнего заказа из шаблона
		/// </summary>
		public int? LastOnlineOrderIdFromTemplate { get; set; }

		/// <summary>
		/// Число месяца. При месячном интервале повторений
		/// </summary>
		public int? DayOfMonth { get; set; }

		/// <summary>
		/// Автор
		/// </summary>
		public string Author { get; set; }

		/// <summary>
		/// День/число
		/// </summary>
		public string DeliveryDayOrDayOfMonth
		{
			get
			{
				if(_deliveryDayOrDayOfMonth is null)
				{
					if(Weekday.HasValue)
					{
						_deliveryDayOrDayOfMonth = Weekday.Value.GetEnumDisplayName(true);
					}
					else if(DayOfMonth.HasValue)
					{
						_deliveryDayOrDayOfMonth = DayOfMonth.ToString();
					}
					else
					{
						_deliveryDayOrDayOfMonth = "Неизвестный день/число";
					}
				}

				return _deliveryDayOrDayOfMonth;
			}
		}

		/// <summary>
		/// Периодичность поставки
		/// </summary>
		public string Frequency
		{
			get
			{
				if(RepeatEveryWeeks.HasValue)
				{
					var repeatEveryWeeksText = new RepeatEveryWeeksConverter()
						.Convert(RepeatEveryWeeks.Value);
					
					_frequency = repeatEveryWeeksText;
				}
				else if(DayOfMonth.HasValue)
				{
					var repeatDayOfMonthText = new DayOfMonthConverter()
						.Convert(DayOfMonth.Value);
					
					_frequency = repeatDayOfMonthText;
				}
				else
				{
					_frequency = "Неизвестная периодичность";
				}

				return _frequency;
			}
		}

		/// <summary>
		/// Ближайшая дата доставки
		/// </summary>
		public string NearestDeliveryDate { get; set; }

		/// <summary>
		/// Последние изменения
		/// </summary>
		public DateTime LastChangesDate { get; set; }
	}
}
