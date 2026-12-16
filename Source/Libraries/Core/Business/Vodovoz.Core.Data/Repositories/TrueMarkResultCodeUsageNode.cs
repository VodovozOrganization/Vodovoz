using Vodovoz.Core.Domain.Edo;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Экземплярный код, использованный как итоговый код строки кода товара, и заказ этой строки
	/// </summary>
	public class TrueMarkResultCodeUsageNode
	{
		/// <summary>
		/// Экземплярный код
		/// </summary>
		public TrueMarkIdentificationCode Code { get; set; }

		/// <summary>
		/// Id строки кода товара
		/// </summary>
		public int ProductCodeId { get; set; }

		/// <summary>
		/// Id заказа строки кода товара, null - заказ не определён
		/// </summary>
		public int? OrderId { get; set; }

		/// <summary>
		/// Причина, по которой агрегатный код с этим кодом нельзя указать целиком, для журнала и текста проблемы
		/// </summary>
		/// <returns>Код и заказ, в котором он использован, или номер строки кода, если заказ не определён</returns>
		public string ToReason() =>
			OrderId.HasValue
				? $"бутылка {Code.IdentificationCode} использована в заказе {OrderId}"
				: $"бутылка {Code.IdentificationCode}: заказ не определён, строка кода {ProductCodeId}";
	}
}
