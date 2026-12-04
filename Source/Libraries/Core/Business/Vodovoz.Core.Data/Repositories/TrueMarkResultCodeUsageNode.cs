namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Экземплярный код, использованный как итоговый код строки кода товара, и заказ этой строки
	/// </summary>
	public class TrueMarkResultCodeUsageNode
	{
		/// <summary>
		/// Id экземплярного кода
		/// </summary>
		public int IdentificationCodeId { get; set; }

		/// <summary>
		/// Id строки кода товара
		/// </summary>
		public int ProductCodeId { get; set; }

		/// <summary>
		/// Id заказа строки кода товара, null - заказ не определён
		/// </summary>
		public int? OrderId { get; set; }
	}
}
