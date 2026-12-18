using System;
using System.Collections.Generic;

namespace Edo.Common
{
	/// <summary>
	/// Дублирование кода: код уже использован в другом месте
	/// </summary>
	public class CodeDuplicatedException : Exception
	{
		public CodeDuplicatedException(string message)
		{
			Message = message ?? throw new ArgumentNullException(nameof(message));
		}

		/// <summary>
		/// Создание исключения по списку причин с ограничением длины текста
		/// </summary>
		/// <param name="reasons">Причины дублирования</param>
		public CodeDuplicatedException(IReadOnlyCollection<string> reasons)
		{
			if(reasons is null)
			{
				throw new ArgumentNullException(nameof(reasons));
			}

			if(reasons.Count == 0)
			{
				throw new ArgumentException("Не передано ни одной причины", nameof(reasons));
			}

			Message = LimitedLengthMessageBuilder.Build(null, reasons);
		}

		public override string Message { get; }
	}
}
