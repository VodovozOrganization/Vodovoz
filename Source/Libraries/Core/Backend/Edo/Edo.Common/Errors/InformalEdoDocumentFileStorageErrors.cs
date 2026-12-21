using Vodovoz.Core.Domain.Results;

namespace Edo.Common.Errors
{
	/// <summary>
	/// Ошибки хранилища PDF неформализованных документов ЭДО
	/// </summary>
	public static class InformalEdoDocumentFileStorageErrors
	{
		/// <summary>
		/// Пустой файл документа
		/// </summary>
		public static Error EmptyFile =>
			new Error(
				typeof(InformalEdoDocumentFileStorageErrors),
				nameof(EmptyFile),
				"Файл документа пустой");
	}
}
