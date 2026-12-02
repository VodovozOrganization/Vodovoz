namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Экземплярный код маркировки
	/// </summary>
	public sealed class TrueMarkCodeHistoryCode
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }

		/// <summary>
		/// GTIN
		/// </summary>
		public string Gtin { get; set; }

		/// <summary>
		/// Серийный номер экземпляра
		/// </summary>
		public string SerialNumber { get; set; }

		/// <summary>
		/// Необработанный код
		/// </summary>
		public string RawCode { get; set; }

		/// <summary>
		/// Признак невалидного кода
		/// </summary>
		public bool IsInvalid { get; set; }

		/// <summary>
		/// Идентификатор родительского группового кода
		/// </summary>
		public int? ParentWaterGroupCodeId { get; set; }

		/// <summary>
		/// Идентификатор родительского транспортного кода
		/// </summary>
		public int? ParentTransportCodeId { get; set; }

		/// <summary>
		/// Код идентификации экземпляра
		/// </summary>
		public string IdentificationCode => $"01{Gtin}21{SerialNumber}";
	}
}
