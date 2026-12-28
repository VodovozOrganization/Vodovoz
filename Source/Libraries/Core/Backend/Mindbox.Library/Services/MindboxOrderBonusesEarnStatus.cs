namespace Mindbox.Library.Services
{
	/// <summary>
	/// Статус начисления бонусов по заказу
	/// </summary>
	public enum MindboxOrderBonusesEarnStatus
	{
		/// <summary>
		/// Бонусы ожидают начисления
		/// </summary>
		Pending = 0,
		/// <summary>
		/// Бонусы начислены
		/// </summary>
		Earned = 1
	}
}
