using System;
using System.Collections.Generic;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Contacts;
using Vodovoz.Domain.Logistic;

namespace VodovozBusiness.Domain.Sale
{
	/// <summary>
	/// Сущность для валидации шаблона автозаказа из карточки ДВ
	/// </summary>
	public class OnlineOrderTemplateValidationEntity
	{
		public IEnumerable<OnlineOrderTemplateSaleItem> SaleItems { get; set; }
		public IEnumerable<OnlineOrderTemplatePromoSet> PromoSets { get; set; }
		public IEnumerable<OnlineOrderTemplateFreeRentPackage> FreeRentPackages { get; set; }
		public int Id { get; set; }
		public Counterparty Counterparty { get; set; }
		public DeliveryPoint DeliveryPoint { get; set; }
		public DeliverySchedule DeliverySchedule { get; set; }
		public OnlineOrderTemplatePaymentType PaymentType { get; set; }
		public TemplateDeliveryScheduleType ScheduleType { get; set; }
		public Phone ContactPhone { get; set; }
		public int? CallBeforeArrivalMinutes { get; set; }
		public int? BottlesReturn { get; set; }
		public int? RepeatEveryWeeks { get; set; }
		public DateTime? FirstDeliveryTime { get; set; }
		public WeekDayName? Weekday { get; set; }
		public int? DayOfMonth { get; set; }
		public decimal? Trifle { get; set; }

		public static OnlineOrderTemplateValidationEntity Create(
			int id,
			Counterparty counterparty,
			DeliveryPoint deliveryPoint,
			DeliverySchedule deliverySchedule,
			Phone contactPhone,
			OnlineOrderTemplatePaymentType paymentType,
			TemplateDeliveryScheduleType scheduleType,
			int? callBeforeArrivalMinutes,
			int? bottlesReturn,
			int? repeatEveryWeeks,
			WeekDayName? weekday,
			DateTime? firstDeliveryTime,
			int? dayOfMonth,
			decimal? trifle,
			IEnumerable<OnlineOrderTemplateSaleItem> saleItems,
			IEnumerable<OnlineOrderTemplatePromoSet> promoSets,
			IEnumerable<OnlineOrderTemplateFreeRentPackage> freeRentPackages
		)
		{
			return new OnlineOrderTemplateValidationEntity
			{
				Id = id,
				Counterparty = counterparty,
				DeliveryPoint = deliveryPoint,
				DeliverySchedule = deliverySchedule,
				ContactPhone = contactPhone,
				PaymentType = paymentType,
				ScheduleType = scheduleType,
				CallBeforeArrivalMinutes = callBeforeArrivalMinutes,
				BottlesReturn = bottlesReturn,
				RepeatEveryWeeks = repeatEveryWeeks,
				Weekday = weekday,
				FirstDeliveryTime = firstDeliveryTime,
				DayOfMonth = dayOfMonth,
				Trifle = trifle,
				SaleItems = saleItems,
				PromoSets = promoSets,
				FreeRentPackages = freeRentPackages
			};
		}
	}
}
