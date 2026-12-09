using Edo.Common.Aggregation;
using System;
using System.Collections.Generic;
using System.Linq;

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
		public const int MaxMessageLength = LimitedLengthMessageBuilder.MaxMessageLength;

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
		public override string Message =>
			LimitedLengthMessageBuilder.Build(
				$"Агрегатов с конфликтами: {Conflicts.Count}",
				Conflicts.Select(x => x.ToString()).ToList());
	}
}
