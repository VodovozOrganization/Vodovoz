namespace Mindbox.Library.Services
{
	/// <summary>
	/// Бонусы по заказу для карточки МП
	/// </summary>
	public sealed class MindboxOrderBonuses
	{
		/// <summary>
		/// Признак доступности данных
		/// </summary>
		public bool IsAvailable { get; set; }
		/// <summary>
		/// Количество списанных баллов
		/// </summary>
		public int? WrittenOff { get; set; }
		/// <summary>
		/// Количество начисленных баллов
		/// </summary>
		public int? Earned { get; set; }
		/// <summary>
		/// Статус начисления баллов
		/// </summary>
		public MindboxOrderBonusesEarnStatus? EarnStatus { get; set; }
		/// <summary>
		/// Итоговая стоимость заказа с учетом доставки
		/// </summary>
		public decimal? TotalPrice { get; set; }
		/// <summary>
		/// Стоимость доставки
		/// </summary>
		public decimal? DeliveryCost { get; set; }

		public static MindboxOrderBonuses Unavailable()
		{
			return new MindboxOrderBonuses { IsAvailable = false };
		}
	}
}
