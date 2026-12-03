using System;

namespace Vodovoz.Core.Domain.Sale
{
	public static class IntervalName
	{
		/// <summary>
		/// Получение названия интервала используя шаблон {hh:mm} - {hh:mm}
		/// </summary>
		/// <param name="from">От</param>
		/// <param name="to">До</param>
		/// <returns></returns>
		public static string FromAndToWithHyphen(TimeSpan from, TimeSpan to)
		{
			return $"{from:hh\\:mm} - {to:hh\\:mm}";
		}
	}
}
