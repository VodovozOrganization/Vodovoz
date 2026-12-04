using System;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Common.Services
{
	/// <summary>
	/// Экземплярный код, использованный как итоговый код строки кода товара другого заказа
	/// </summary>
	public class TrueMarkCodeUsageInOtherOrder
	{
		public TrueMarkCodeUsageInOtherOrder(TrueMarkIdentificationCode code, int? orderId, int productCodeId)
		{
			Code = code ?? throw new ArgumentNullException(nameof(code));
			OrderId = orderId;
			ProductCodeId = productCodeId;
		}

		/// <summary>
		/// Экземплярный код
		/// </summary>
		public TrueMarkIdentificationCode Code { get; }

		/// <summary>
		/// Id заказа, в котором использован код, null - заказ не определён
		/// </summary>
		public int? OrderId { get; }

		/// <summary>
		/// Id строки кода товара, в которой код указан итоговым
		/// </summary>
		public int ProductCodeId { get; }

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
