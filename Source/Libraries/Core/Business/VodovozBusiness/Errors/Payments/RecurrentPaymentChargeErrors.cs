using Vodovoz.Core.Domain.Results;

namespace VodovozBusiness.Errors.Payments
{
	/// <summary>
	/// Ошибки сценария ручного повторного списания по кнопке "Повторить списание" (ТЗ 5904, п.3.2)
	/// </summary>
	public static class RecurrentPaymentChargeErrors
	{
		/// <summary>
		/// По заказу уже выполняется попытка списания
		/// </summary>
		public static Error AnotherAttemptInProgress => new Error(
			"409",
			"По этому заказу уже выполняется попытка списания, повторите позже");

		/// <summary>
		/// Заказ уже оплачен
		/// </summary>
		public static Error OrderAlreadyPaid => new Error(
			"409",
			"Заказ уже оплачен, повторное списание невозможно");

		/// <summary>
		/// Заказ отменен
		/// </summary>
		public static Error OrderCanceled => new Error(
			"409",
			"Заказ отменен, списание невозможно");

		/// <summary>
		/// Недопустимая форма оплаты для рекуррентного списания
		/// </summary>
		public static Error InvalidPaymentType => new Error(
			"409",
			"Списание по сохраненной карте недоступно для этого заказа");

		/// <summary>
		/// У шаблона автозаказа нет сохраненного токена рекуррентного платежа
		/// </summary>
		public static Error NoToken => new Error(
			"409",
			"У автозаказа нет привязанной карты для списания");

		/// <summary>
		/// У онлайн заказа нет шаблона автозаказа
		/// </summary>
		public static Error TemplateNotFound => new Error(
			"404",
			"Онлайн заказ не привязан к автозаказу");
	}
}
