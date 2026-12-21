using Vodovoz.Core.Domain.Edo.Bills;

namespace Edo.Documents.Services
{
	/// <summary>
	/// Сравнение данных счета ЭДО по содержанию печатной формы
	/// </summary>
	public interface IEdoBillDocumentComparer
	{
		/// <summary>
		/// Проверяет, совпадают ли данные двух счетов по содержанию
		/// </summary>
		/// <param name="sent">Данные отправленного счета</param>
		/// <param name="current">Данные счета по текущим данным</param>
		/// <returns>true, если содержание счетов совпадает</returns>
		bool AreEqual(EdoBillDocument sent, EdoBillDocument current);
	}
}
