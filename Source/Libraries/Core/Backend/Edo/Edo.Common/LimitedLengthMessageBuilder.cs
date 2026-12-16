using QS.Utilities;
using System.Collections.Generic;
using System.Text;

namespace Edo.Common
{
	/// <summary>
	/// Сборка текста сообщения из описаний с ограничением длины: целые описания, пока помещаются, и число не показанных
	/// </summary>
	internal static class LimitedLengthMessageBuilder
	{
		/// <summary>
		/// Максимальная длина текста сообщения
		/// </summary>
		public const int MaxMessageLength = 1000;

		private const string _separator = "; ";

		/// <summary>
		/// Сборка текста сообщения
		/// </summary>
		/// <param name="header">Заголовок сообщения, null - без заголовка</param>
		/// <param name="descriptions">Описания</param>
		/// <returns>Текст сообщения не длиннее <see cref="MaxMessageLength"/></returns>
		public static string Build(string header, IReadOnlyCollection<string> descriptions)
		{
			var message = new StringBuilder(header ?? string.Empty);
			var maxDescriptionsLength = MaxMessageLength - GetNotShownSuffix(descriptions.Count).Length;
			var shownCount = 0;

			foreach(var description in descriptions)
			{
				var part = message.Length == 0 ? description : $"{_separator}{description}";

				if(message.Length + part.Length > maxDescriptionsLength)
				{
					break;
				}

				message.Append(part);
				shownCount++;
			}

			if(shownCount < descriptions.Count)
			{
				var suffix = GetNotShownSuffix(descriptions.Count - shownCount);
				message.Append(message.Length == 0 ? suffix.Substring(_separator.Length) : suffix);
			}

			return message.ToString();
		}

		private static string GetNotShownSuffix(int notShownCount) =>
			_separator + NumberToTextRus.FormatCase(notShownCount, "и ещё {0} код", "и ещё {0} кода", "и ещё {0} кодов");
	}
}
