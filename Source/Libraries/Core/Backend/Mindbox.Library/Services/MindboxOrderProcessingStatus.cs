namespace Mindbox.Library.Services
{
	/// <summary>
	/// Статус обработки заказа в Mindbox
	/// </summary>
	public enum MindboxOrderProcessingStatus
	{
		/// <summary>
		/// Статус не распознан
		/// </summary>
		Unknown = 0,

		/// <summary>
		/// Заказ найден
		/// </summary>
		Found = 1,

		/// <summary>
		/// Заказ обработан
		/// </summary>
		Processed = 2,

		/// <summary>
		/// Заказ не обработан
		/// </summary>
		NotProcessed = 3,

		/// <summary>
		/// Заказ создан
		/// </summary>
		Created = 4,

		/// <summary>
		/// Заказ обновлён
		/// </summary>
		Updated = 5,

		/// <summary>
		/// Цена заказа изменилась
		/// </summary>
		PriceHasBeenChanged = 6,

		/// <summary>
		/// Заказ рассчитан
		/// </summary>
		Calculated = 7
	}
}
