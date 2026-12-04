using Edo.Common.Aggregation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Edo.Common.Services
{
	/// <summary>
	/// Использование кодов и агрегатных кодов над ними в других заказах
	/// </summary>
	public class TrueMarkCodesUsageInOtherOrders
	{
		public TrueMarkCodesUsageInOtherOrders(
			IReadOnlyDictionary<int, TrueMarkCodeUsageInOtherOrder> codeUsages,
			IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder> aggregateCodesWithBottlesInOtherOrders)
		{
			CodeUsages = codeUsages ?? throw new ArgumentNullException(nameof(codeUsages));
			AggregateCodesWithBottlesInOtherOrders = aggregateCodesWithBottlesInOtherOrders
				?? throw new ArgumentNullException(nameof(aggregateCodesWithBottlesInOtherOrders));
		}

		/// <summary>
		/// Ни коды, ни агрегатные коды в других заказах не использованы
		/// </summary>
		public static TrueMarkCodesUsageInOtherOrders Empty { get; } = new TrueMarkCodesUsageInOtherOrders(
			new Dictionary<int, TrueMarkCodeUsageInOtherOrder>(),
			new List<TrueMarkAggregateCodeWithBottleInOtherOrder>());

		/// <summary>
		/// Проверенные коды документа, использованные в других заказах, по Id экземплярного кода
		/// </summary>
		public IReadOnlyDictionary<int, TrueMarkCodeUsageInOtherOrder> CodeUsages { get; }

		/// <summary>
		/// Агрегатные коды над проверенными кодами, бутылка которых использована в другом заказе
		/// </summary>
		public IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder> AggregateCodesWithBottlesInOtherOrders { get; }

		/// <summary>
		/// Групповые коды из <see cref="AggregateCodesWithBottlesInOtherOrders"/>
		/// </summary>
		public IEnumerable<TrueMarkAggregateCodeWithBottleInOtherOrder> GroupCodesWithBottlesInOtherOrders =>
			AggregateCodesWithBottlesInOtherOrders.Where(x => x.Kind == TrueMarkAggregateCodeKind.Group);
	}
}
