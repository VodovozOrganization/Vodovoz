using System.Collections.Generic;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Данные истории кода маркировки в ДВ
	/// </summary>
	public sealed class TrueMarkCodeHistoryData
	{
		/// <summary>
		/// Экземплярные коды, найденные по искомому коду
		/// </summary>
		public IList<TrueMarkCodeHistoryCode> Codes { get; set; } = new List<TrueMarkCodeHistoryCode>();

		/// <summary>
		/// Агрегации, в которые входит код
		/// </summary>
		public IList<TrueMarkCodeHistoryAggregation> Aggregations { get; set; } = new List<TrueMarkCodeHistoryAggregation>();

		/// <summary>
		/// Коды товаров ЧЗ, связанные с найденными экземплярными кодами
		/// </summary>
		public IList<TrueMarkCodeHistoryProductCode> ProductCodes { get; set; } = new List<TrueMarkCodeHistoryProductCode>();

		/// <summary>
		/// Задачи ЭДО, связанные с кодами товаров
		/// </summary>
		public IList<TrueMarkCodeHistoryTask> Tasks { get; set; } = new List<TrueMarkCodeHistoryTask>();

		/// <summary>
		/// Заказы, связанные с кодами товаров
		/// </summary>
		public IList<TrueMarkCodeHistoryOrder> Orders { get; set; } = new List<TrueMarkCodeHistoryOrder>();

		/// <summary>
		/// Документооборот, связанный с кодами товаров
		/// </summary>
		public IList<TrueMarkCodeHistoryDocumentFlow> DocumentFlows { get; set; } = new List<TrueMarkCodeHistoryDocumentFlow>();
	}
}
