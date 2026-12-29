using TrueMark.Contracts;
using System;

namespace Vodovoz.Core.Domain.TrueMark
{
	/// <summary>
	/// Вспомогательные методы для работы с кодами маркировки «Честный знак».
	/// </summary>
	public static class TrueMarkCodeHelper
	{
		/// <summary>
		/// Извлекает серийный номер из кода идентификации формата GS1: 01{GTIN}21{SerialNumber}.
		/// </summary>
		/// <param name="identificationCode">Код идентификации</param>
		/// <param name="gtin">GTIN товара (14 цифр)</param>
		/// <returns>Серийный номер товара</returns>
		public static string ExtractSerialNumber(string identificationCode, string gtin)
		{
			if(string.IsNullOrWhiteSpace(identificationCode))
			{
				return string.Empty;
			}

			// Стандартный формат GS1: 01 + 14 цифр GTIN + 21 + SerialNumber
			if(identificationCode.Length > 18
				&& identificationCode.StartsWith("01", StringComparison.Ordinal)
				&& identificationCode.Substring(16, 2) == "21")
			{
				return identificationCode.Substring(18);
			}

			if(!string.IsNullOrEmpty(gtin) && identificationCode.Contains(gtin))
			{
				var gtinIndex = identificationCode.IndexOf(gtin, StringComparison.Ordinal);
				var afterGtin = identificationCode.Substring(gtinIndex + gtin.Length);
				if(afterGtin.StartsWith("21", StringComparison.Ordinal))
				{
					return afterGtin.Substring(2);
				}
			}

			// Не GS1 и GTIN не найден — серийник извлечь нельзя.
			// Раньше здесь стоял Replace(gtin ?? "", ""), который при пустом GTIN бросал ArgumentException.
			return string.Empty;
		}

		/// <summary>
		/// Заполнены ключ и значение кода проверки
		/// </summary>
		/// <param name="checkCodeKey">Ключ кода проверки</param>
		/// <param name="checkCodeValue">Значение кода проверки</param>
		/// <returns>true, если заполнены и ключ, и значение</returns>
		public static bool HasCheckCode(string checkCodeKey, string checkCodeValue) =>
			!string.IsNullOrEmpty(checkCodeKey) && !string.IsNullOrEmpty(checkCodeValue);

		/// <summary>
		/// Формирует код маркировки для фискального чека (CashReceiptCode, тег 1162 / 1260 ФФД 1.2).
		/// Код проверки собирается из идентификатора применения и значения, а при наличии —
		/// и криптографической части (AI 92). Товарная группа на формат не влияет.
		/// </summary>
		public static string FormatCashReceiptCode(
			string identificationCode,
			string checkCodeKey,
			string checkCodeValue,
			string cryptoTailKey,
			string cryptoTailValue)
		{
			if(!HasCheckCode(checkCodeKey, checkCodeValue))
			{
				return identificationCode;
			}

			var code = $"{identificationCode}\u001d{checkCodeKey}{checkCodeValue}";

			if(!string.IsNullOrEmpty(cryptoTailKey) && !string.IsNullOrEmpty(cryptoTailValue))
			{
				code += $"\u001d{cryptoTailKey}{cryptoTailValue}";
			}

			return code;
		}
	}
}
