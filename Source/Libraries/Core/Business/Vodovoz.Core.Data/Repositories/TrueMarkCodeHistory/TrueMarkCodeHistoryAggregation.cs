namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Агрегация, в которую входит экземплярный код
	/// </summary>
	public sealed class TrueMarkCodeHistoryAggregation
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// Код агрегации
		/// </summary>
		public string Code { get; set; }

		/// <summary>
		/// Отображаемый тип агрегации
		/// </summary>
		public string Type { get; set; }

		/// <summary>
		/// GTIN группового кода, для транспортного кода не заполняется
		/// </summary>
		public string Gtin { get; set; }

		/// <summary>
		/// Серийный номер группового кода, для транспортного кода не заполняется
		/// </summary>
		public string SerialNumber { get; set; }

		/// <summary>
		/// Признак невалидного кода
		/// </summary>
		public bool IsInvalid { get; set; }

		/// <summary>
		/// Идентификатор родительской агрегации
		/// </summary>
		public int? ParentId { get; set; }

		/// <summary>
		/// Тип родительской агрегации
		/// </summary>
		public string ParentType { get; set; }

		/// <summary>
		/// Идентификатор экземплярного кода, для цепочки которого построена агрегация
		/// </summary>
		public int CodeId { get; set; }
	}
}
