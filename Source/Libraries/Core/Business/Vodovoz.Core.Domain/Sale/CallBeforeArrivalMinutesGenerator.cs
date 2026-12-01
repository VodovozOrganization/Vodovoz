namespace Vodovoz.Core.Domain.Sale
{
	/// <summary>
	/// Генератор списка значений для отзвона за
	/// </summary>
	public class CallBeforeArrivalMinutesGenerator
	{
		/// <summary>
		/// Значения по умолчанию
		/// </summary>
		/// <returns>Список отзвона за(минуты)</returns>
		public static int?[] Default() => new int?[] { null, 15, 30, 60 };
	}
}
