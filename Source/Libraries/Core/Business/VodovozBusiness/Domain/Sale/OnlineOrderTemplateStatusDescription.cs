namespace VodovozBusiness.Domain.Sale
{
	public static class OnlineOrderTemplateStatusDescription
	{
		/// <summary>
		/// Детализации для проблемы с оплатой (токен)
		/// </summary>
		public static class TokenProblemDescription
		{
			/// <summary>
			/// Карта не привязана
			/// </summary>
			public static string CardNotLinked => "Карта не привязана";

			/// <summary>
			/// Недостаточно средств
			/// </summary>
			public static string NotEnoughFunds => "Не удалось списать оплату: недостаточно средств";
		}

		/// <summary>
		/// Детализации для статуса "требуются изменения параметров шаблона автозаказа"
		/// </summary>
		public static class RequiresAttentionDescription
		{
			/// <summary>
			/// Расхождение параметров шаблона (интервал, номенклатура и т.п.)
			/// </summary>
			public static string ParameterDiscrepancy =>
				"Параметры автозаказа изменились. Менеджер свяжется с вами";

			/// <summary>
			/// Исходный заказ на ручной обработке, автозаказ не оплачен
			/// </summary>
			/// <param name="autoOrderId">Идентификатор автозаказа</param>
			/// <returns></returns>
			public static string AutoOrderUnPaid(int autoOrderId) =>
				$"Заказ №{autoOrderId} не оплачен. Менеджер свяжется с вами";
		}
	}
}