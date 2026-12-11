using System;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Признаки прохождения через ЧЗ документооборота Такском
	/// </summary>
	public class DocflowSignNode
	{
		/// <summary>
		/// Время создания документооборота
		/// </summary>
		public DateTime CreationTime { get; set; }

		/// <summary>
		/// Текущий статус прослеживаемости в ЧЗ
		/// </summary>
		public TrueMarkTraceabilityStatus? TrueMarkTraceabilityStatus { get; set; }
	}
}
