using Edo.Common.Aggregation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Edo.Common.Services
{
	/// <summary>
	/// Результат проверки кодов и агрегатов на использование в других заказах
	/// </summary>
	public class TrueMarkCodesUsageCheckResult
	{
		public TrueMarkCodesUsageCheckResult(
			IReadOnlyDictionary<int, CodeUsageInOtherOrder> codeUsages,
			IReadOnlyList<BusyAggregate> busyAggregates)
		{
			CodeUsages = codeUsages ?? throw new ArgumentNullException(nameof(codeUsages));
			BusyAggregates = busyAggregates ?? throw new ArgumentNullException(nameof(busyAggregates));
		}

		/// <summary>
		/// Пустой результат: занятых кодов и агрегатов нет
		/// </summary>
		public static TrueMarkCodesUsageCheckResult Empty { get; } = new TrueMarkCodesUsageCheckResult(
			new Dictionary<int, CodeUsageInOtherOrder>(),
			new List<BusyAggregate>());

		/// <summary>
		/// Проверенные коды документа, использованные в других заказах, по Id экземплярного кода
		/// </summary>
		public IReadOnlyDictionary<int, CodeUsageInOtherOrder> CodeUsages { get; }

		/// <summary>
		/// Агрегаты над проверенными кодами, бутылка которых использована в другом заказе
		/// </summary>
		public IReadOnlyList<BusyAggregate> BusyAggregates { get; }

		/// <summary>
		/// Занятые групповые коды
		/// </summary>
		public IEnumerable<BusyAggregate> BusyGroupCodes => BusyAggregates.Where(x => x.Kind == AggregateKind.Group);
	}
}
