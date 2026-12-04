using TrueMark.Contracts;
using Vodovoz.Core.Domain.TrueMark;

namespace Vodovoz.Core.Domain.Interfaces.TrueMark
{
	/// <summary>
	/// Общий интерфейс распарсенного кода маркировки «Честный знак».
	/// Реализуется кодами разных товарных групп (вода, корма для животных).
	/// </summary>
	public interface ITrueMarkCode
	{
		/// <summary>
		/// Исходный (нормализованный) код маркировки
		/// </summary>
		string SourceCode { get; set; }

		/// <summary>
		/// Код GTIN товара
		/// </summary>
		string Gtin { get; set; }

		/// <summary>
		/// Серийный номер экземпляра
		/// </summary>
		string SerialNumber { get; set; }

		/// <summary>
		/// Ключ кода проверки — идентификатор применения первой группы кода проверки:
		/// <c>91</c> (идентификатор ключа проверки, корма, п. 49 ПП № 674)
		/// либо <c>93</c> (код проверки, вода и короткая структура кормов, п. 50).
		/// </summary>
		string CheckCodeKey { get; set; }

		/// <summary>
		/// Значение кода проверки — данные после <see cref="CheckCodeKey"/> (4 символа).
		/// </summary>
		string CheckCodeValue { get; set; }

		/// <summary>
		/// Ключ криптографической части кода проверки: <c>92</c> (значение кода проверки)
		/// для 4-групповой структуры кормов; <c>null</c>, если криптографической части нет.
		/// </summary>
		string CryptoTailKey { get; set; }

		/// <summary>
		/// Значение криптографической части кода проверки (44 символа) — данные после <see cref="CryptoTailKey"/>.
		/// </summary>
		string CryptoTailValue { get; set; }

		/// <summary>
		/// Товарная группа, к которой относится код
		/// </summary>
		TrueMarkProductGroup ProductGroup { get; set; }
	}
}
