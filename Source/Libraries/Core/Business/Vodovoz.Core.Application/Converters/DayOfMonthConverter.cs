using System.Text;
using Vodovoz.Core.Domain.Sale.Converters;

namespace Vodovoz.Core.Application.Converters
{
	/// <inheritdoc/>
	public class DayOfMonthConverter : IDayOfMonthConverter
	{
		/// <inheritdoc/>
		public string Convert(int dayOfMonth)
		{
			var sb = new StringBuilder();
			sb.Append(dayOfMonth);
			sb.Append(' ');
			sb.Append("числа");
			
			return sb.ToString();
		}
	}
}
