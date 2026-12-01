namespace Vodovoz.Core.Domain.Sale.Converters
{
	/// <summary>
	/// Конвертер недельных повторений в строку
	/// </summary>
	public interface IRepeatEveryWeeksConverter
	{
		/// <summary>
		/// Получение строковой записи недельного повторения из числового значения
		/// </summary>
		/// <param name="repeatEveryWeeks">Числовое значение повторения</param>
		/// <returns>Строковое представление повторения</returns>
		string Convert(int repeatEveryWeeks);
	}
}
