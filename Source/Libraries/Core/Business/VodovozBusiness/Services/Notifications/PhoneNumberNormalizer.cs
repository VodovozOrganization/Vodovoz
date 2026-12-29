using System;
using System.Linq;

namespace Vodovoz.Services.Notifications
{
	/// <summary>
	/// Приводит номер телефона к единому виду
	/// </summary>
	public static class PhoneNumberNormalizer
	{
		/// <summary>
		/// Оставляет 10 цифр без кода страны: 9991234567.
		/// Возвращает <c>null</c>, если номер не похож на российский мобильный или городской
		/// </summary>
		public static string Normalize(string phone)
		{
			if(string.IsNullOrWhiteSpace(phone))
			{
				return null;
			}

			var digits = new string(phone.Where(char.IsDigit).ToArray());

			if(digits.Length == 11 && (digits[0] == '7' || digits[0] == '8'))
			{
				return digits.Substring(1);
			}

			return digits.Length == 10 ? digits : null;
		}
	}
}
