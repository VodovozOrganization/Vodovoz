using System;
using System.Collections.Generic;

namespace Edo.Common.Aggregation
{
	/// <summary>
	/// Что после применения сверки агрегатных кодов нельзя указать в документе целиком
	/// </summary>
	public class TrueMarkAggregateCodesReconciliationApplyResult
	{
		/// <summary>
		/// Результат применения сверки
		/// </summary>
		/// <param name="notWholeGroupCodeIds">Id групповых кодов, которые нельзя указать целиком</param>
		/// <param name="rootTransportCodeIdsToDetach">Id корневых транспортных кодов, которые нельзя указать в документе</param>
		public TrueMarkAggregateCodesReconciliationApplyResult(
			IEnumerable<int> notWholeGroupCodeIds,
			IEnumerable<int> rootTransportCodeIdsToDetach)
		{
			NotWholeGroupCodeIds = new HashSet<int>(
				notWholeGroupCodeIds ?? throw new ArgumentNullException(nameof(notWholeGroupCodeIds)));
			RootTransportCodeIdsToDetach = new HashSet<int>(
				rootTransportCodeIdsToDetach ?? throw new ArgumentNullException(nameof(rootTransportCodeIdsToDetach)));
		}

		/// <summary>
		/// Id групповых кодов, которые нельзя указать целиком
		/// </summary>
		public IReadOnlyCollection<int> NotWholeGroupCodeIds { get; }

		/// <summary>
		/// Id корневых транспортных кодов, которые нельзя указать в документе: в их дереве есть транспортный код,
		/// который нельзя указать целиком
		/// </summary>
		public IReadOnlyCollection<int> RootTransportCodeIdsToDetach { get; }
	}
}
