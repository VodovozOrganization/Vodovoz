using TrueMark.Contracts;
using Vodovoz.Core.Domain.Interfaces.TrueMark;
using Vodovoz.Core.Domain.TrueMark;

namespace Vodovoz.Models.TrueMark
{
	/// <summary>
	/// Распарсенный код маркировки «Честный знак» (вода, корма для животных и другие товарные группы).
	/// </summary>
	public class TrueMarkCode : ITrueMarkCode
	{
		/// <summary>
		/// Исходный нормализованный код маркировки
		/// </summary>
		public string SourceCode { get; set; }

		/// <summary>
		/// Код GTIN
		/// </summary>
		public string Gtin { get; set; }

		/// <summary>
		/// Серийный номер экземпляра
		/// </summary>
		public string SerialNumber { get; set; }

		/// <summary>
		/// Ключ кода проверки — идентификатор применения первой группы кода проверки:
		/// <c>91</c> (идентификатор ключа проверки, корма, п. 49 ПП № 674)
		/// либо <c>93</c> (код проверки, вода и короткая структура кормов, п. 50).
		/// </summary>
		public string CheckCodeKey { get; set; }

		/// <summary>
		/// Значение кода проверки — данные после <see cref="CheckCodeKey"/> (4 символа).
		/// </summary>
		public string CheckCodeValue { get; set; }

		/// <summary>
		/// Ключ криптографической части кода проверки: <c>92</c> (значение кода проверки)
		/// для 4-групповой структуры кормов; <c>null</c>, если криптографической части нет.
		/// </summary>
		public string CryptoTailKey { get; set; }

		/// <summary>
		/// Значение криптографической части кода проверки (44 символа) — данные после <see cref="CryptoTailKey"/>.
		/// </summary>
		public string CryptoTailValue { get; set; }

		/// <summary>
		/// Товарная группа маркировки
		/// </summary>
		public TrueMarkProductGroup ProductGroup { get; set; }
	}
}
