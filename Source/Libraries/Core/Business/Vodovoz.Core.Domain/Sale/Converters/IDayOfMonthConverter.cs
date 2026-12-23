namespace Vodovoz.Core.Domain.Sale.Converters
{
	/// <summary>
	/// Конвертер недельных повторений в строку
	/// </summary>
	public interface IDayOfMonthConverter
	{
		/// <summary>
		/// Получение строковой записи месячного повторения из числового значения
		/// </summary>
		/// <param name="dayOfMonth">Число месяца</param>
		/// <returns>Строковое представление повторения</returns>
		string Convert(int dayOfMonth);
	}
}
