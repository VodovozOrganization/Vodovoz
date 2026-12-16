using Vodovoz.Core.Domain.Results;

namespace VodovozBusiness.Errors.Sale
{
	public static class OnlineOrderTemplateApiErrors
	{
		/// <summary>
		/// Нельзя подключить автозаказ без данных по клиенту
		/// </summary>
		public static Error OrderTemplateNotFound => new Error("404", "Автозаказ не найден");

		/// <summary>
		/// Нельзя подключить автозаказ без данных по клиенту
		/// </summary>
		public static Error IsEmptyCounterparty => new Error("400", "Нельзя подключить автозаказ без данных по клиенту");

		/// <summary>
		/// Нельзя подключить автозаказ без данных по пользователю
		/// </summary>
		public static Error IsEmptyExternalCounterparty => new Error("400", "Нельзя подключить автозаказ без данных по пользователю");

		/// <summary>
		/// Отсутствует число месяца при указанном типе доставки
		/// </summary>
		public static Error IsEmptyScheduleMonthDay => new Error("400", "Отсутствует число месяца при указанном типе доставки");

		/// <summary>
		/// Недопустимое число месяца
		/// </summary>
		public static Error IsScheduleMonthDayInvalid => new Error("400", "Недопустимое число месяца");

		/// <summary>
		/// Отсутствует день недели при указанном типе доставки
		/// </summary>
		public static Error IsEmptyScheduleWeekDay => new Error("400", "Отсутствует день недели при указанном типе доставки");

		/// <summary>
		/// Отсутствует периодичность доставки
		/// </summary>
		public static Error IsEmptyScheduleRepeatEveryWeeks => new Error("400", "Отсутствует периодичность доставки");

		/// <summary>
		/// Недопустимая периодичность
		/// </summary>
		public static Error IsScheduleRepeatEveryWeeksInvalid => new Error("400", "Недопустимая периодичность");

		/// <summary>
		/// Отсутствует дата первой доставки
		/// </summary>
		public static Error IsEmptyScheduleFirstDeliveryDate => new Error("400", "Отсутствует дата первой доставки");

		/// <summary>
		/// Неизвестный интервал доставки
		/// </summary>
		public static Error IsDeliveryScheduleUnknown => new Error("400", "Неизвестный интервал доставки");

		/// <summary>
		/// Недопустимый интервал доставки
		/// </summary>
		public static Error IsDeliveryScheduleInvalid => new Error("400", "Недопустимый интервал доставки");
		
		/// <summary>
		/// Выбранная дата первой доставки недоступна
		/// </summary>
		public static Error OrderTemplateDateUnavailable => new Error("400", "Выбранная дата первой доставки недоступна. Выберите другую");
		
		/// <summary>
		/// Время на подключение автозаказа истекло
		/// </summary>
		public static Error OrderTemplateSetupExpired => new Error(
			"400",
			"Время на подключение автозаказа истекло. Заказ оформлен, с вами свяжется менеджер"
			);
		
		/// <summary>
		/// Автозаказ по этому заказу уже подключён
		/// </summary>
		public static Error OrderTemplateAlreadyExists => new Error(
			"409",
			"Автозаказ по этому заказу уже подключён"
			);
		
		/// <summary>
		/// Шаблон автозаказа нельзя остановить
		/// </summary>
		public static Error OrderTemplatePauseUnavailable => new Error(
			"409",
			"Автозаказ нельзя остановить"
			);
		
		/// <summary>
		/// Шаблон не принадлежит клиенту
		/// </summary>
		public static Error IsTemplateNotBelongCounterparty =>
			new Error("400", "Автозаказ не принадлежит клиенту");
		
		/// <summary>
		/// Автозаказ недоступен для этого заказа
		/// </summary>
		public static Error IsOrderTemplateUnavailable =>
			new Error("400", "Автозаказ недоступен для этого заказа");

		/// <summary>
		/// Достигнуто максимальное количество активных автозаказов
		/// </summary>
		public static Error OrderTemplatesLimitExceeded(string code) =>
			new Error(code, "Достигнуто максимальное количество активных автозаказов");

		/// <summary>
		/// Автозаказ нельзя возобновить
		/// </summary>
		public static Error OrderTemplateActionUnavailable => new Error("409", "Автозаказ нельзя возобновить");

		/// <summary>
		/// Необходимо обновить способ оплаты
		/// </summary>
		public static Error OrderTemplatePaymentMethodRequired => new Error("409", "Обновите способ оплаты, чтобы возобновить автозаказ");

		/// <summary>
		/// Адрес доставки недоступен
		/// </summary>
		public static Error OrderTemplateAddressUnavailable => new Error("400", "Доставка по этому адресу недоступна. Удалите автозаказ и подключите новый");

		/// <summary>
		/// Интервал доставки недоступен
		/// </summary>
		public static Error OrderTemplateIntervalUnavailable => new Error("400", "Интервал доставки больше недоступен. Удалите автозаказ и подключите новый");

		/// <summary>
		/// Автозаказ нельзя архивировать
		/// </summary>
		public static Error OrderTemplateArchiveUnavailable => new Error("409", "Автозаказ нельзя архивировать");

		/// <summary>
		/// Шаблон нельзя перевести в статус проблемы с оплатой
		/// </summary>
		public static Error MoveToPaymentProblemUnavailable => new Error(
			"409",
			"Автозаказ нельзя перевести в статус проблемы с оплатой"
		);
	}
}
