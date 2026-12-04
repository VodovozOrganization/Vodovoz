using Edo.Common.Aggregation;
using QS.Utilities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Edo.Common
{
	/// <summary>
	/// Конфликт агрегатных кодов: их нельзя использовать без изменения их связей
	/// </summary>
	public class TrueMarkAggregateCodeConflictException : Exception
	{
		/// <summary>
		/// Максимальная длина текста сообщения
		/// </summary>
		public const int MaxMessageLength = 1000;

		private const string _separator = "; ";

		/// <summary>
		/// Создание исключения по списку конфликтов агрегатных кодов
		/// </summary>
		/// <param name="conflicts">Конфликты агрегатных кодов</param>
		public TrueMarkAggregateCodeConflictException(IReadOnlyCollection<TrueMarkAggregateCodeConflictItem> conflicts)
		{
			if(conflicts is null)
			{
				throw new ArgumentNullException(nameof(conflicts));
			}

			if(conflicts.Count == 0)
			{
				throw new ArgumentException("Не передано ни одного агрегатного кода", nameof(conflicts));
			}

			Conflicts = conflicts;
		}

		/// <summary>
		/// Конфликты агрегатных кодов
		/// </summary>
		public IReadOnlyCollection<TrueMarkAggregateCodeConflictItem> Conflicts { get; }

		/// <inheritdoc/>
		public override string Message => BuildMessage();

		private string BuildMessage()
		{
			var message = new StringBuilder($"Агрегатов с конфликтами: {Conflicts.Count}");
			var maxConflictsLength = MaxMessageLength - GetNotShownSuffix(Conflicts.Count).Length;
			var shownCount = 0;

			foreach(var conflict in Conflicts)
			{
				var description = $"{_separator}{conflict}";

				if(message.Length + description.Length > maxConflictsLength)
				{
					break;
				}

				message.Append(description);
				shownCount++;
			}

			if(shownCount < Conflicts.Count)
			{
				message.Append(GetNotShownSuffix(Conflicts.Count - shownCount));
			}

			return message.ToString();
		}

		private static string GetNotShownSuffix(int notShownCount) =>
			_separator + NumberToTextRus.FormatCase(notShownCount, "и ещё {0} код", "и ещё {0} кода", "и ещё {0} кодов");
	}
}
