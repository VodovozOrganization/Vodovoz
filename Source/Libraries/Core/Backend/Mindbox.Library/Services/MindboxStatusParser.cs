using System;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Преобразование строковых статусов Mindbox в типизированные значения
	/// </summary>
	internal static class MindboxStatusParser
	{
		/// <summary>
		/// Преобразует строковый статус Mindbox в enum без учета регистра
		/// </summary>
		/// <typeparam name="TEnum">Тип перечисления</typeparam>
		/// <param name="value">Строковый статус Mindbox</param>
		/// <returns>Распознанное значение либо значение по умолчанию</returns>
		public static TEnum Parse<TEnum>(string value)
			where TEnum : struct
		{
			return Enum.TryParse(value, true, out TEnum result) && Enum.IsDefined(typeof(TEnum), result)
				? result
				: default;
		}
	}
}
