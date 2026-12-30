namespace Mindbox.Library.Services
{
	/// <summary>
	/// Тип применённой к строке заказа промоакции, влияющей на бонусы
	/// </summary>
	public enum MindboxAppliedPromotionType
	{
		/// <summary>
		/// Тип не распознан
		/// </summary>
		Unknown = 0,

		/// <summary>
		/// Списание бонусных баллов
		/// </summary>
		SpentBonusPoints = 1,

		/// <summary>
		/// Начисление бонусных баллов
		/// </summary>
		EarnedBonusPoints = 2,

		/// <summary>
		/// Скидка
		/// </summary>
		Discount = 3
	}
}
