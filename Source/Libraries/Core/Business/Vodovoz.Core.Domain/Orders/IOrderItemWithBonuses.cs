namespace Vodovoz.Core.Domain.Orders
{
	/// <summary>
	/// Строка заказа, для которой учитываются списанные бонусы
	/// </summary>
	public interface IOrderItemWithBonuses
	{
		/// <summary>
		/// Количество списанных бонусов
		/// </summary>
		int BonusesWrittenOff { get; }
	}
}
