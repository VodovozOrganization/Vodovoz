namespace Vodovoz.ViewModels.TrueMark
{
	/// <summary>
	/// Тип узла дерева истории кода маркировки
	/// </summary>
	public enum TrueMarkCodeHistoryNodeType
	{
		/// <summary>
		/// Группа истории
		/// </summary>
		Group,

		/// <summary>
		/// Экземплярный код ЧЗ
		/// </summary>
		Code,

		/// <summary>
		/// Агрегация группового или транспортного кода
		/// </summary>
		Aggregation,

		/// <summary>
		/// Код товара ЧЗ
		/// </summary>
		ProductCode,

		/// <summary>
		/// Задача ЭДО
		/// </summary>
		Task,

		/// <summary>
		/// Заказ
		/// </summary>
		Order,

		/// <summary>
		/// Документооборот
		/// </summary>
		DocumentFlow,

		/// <summary>
		/// Документ, в котором использован код
		/// </summary>
		SourceDocument
	}
}
