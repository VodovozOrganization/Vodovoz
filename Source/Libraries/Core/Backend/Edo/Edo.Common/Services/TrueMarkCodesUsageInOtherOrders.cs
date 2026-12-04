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
			IReadOnlyList<TrueMarkAggregateCodeUsedInOtherOrder> aggregateCodes)
		{
			CodeUsages = codeUsages ?? throw new ArgumentNullException(nameof(codeUsages));
			AggregateCodes = aggregateCodes ?? throw new ArgumentNullException(nameof(aggregateCodes));
		}

		/// <summary>
		/// Ни коды, ни агрегатные коды в других заказах не использованы
		/// </summary>
		public static TrueMarkCodesUsageInOtherOrders Empty { get; } = new TrueMarkCodesUsageInOtherOrders(
			new Dictionary<int, TrueMarkCodeUsageInOtherOrder>(),
			new List<TrueMarkAggregateCodeUsedInOtherOrder>());

		/// <summary>
		/// Проверенные коды документа, использованные в других заказах, по Id экземплярного кода
		/// </summary>
		public IReadOnlyDictionary<int, TrueMarkCodeUsageInOtherOrder> CodeUsages { get; }

		/// <summary>
		/// Агрегатные коды над проверенными кодами, бутылка которых использована в другом заказе
		/// </summary>
		public IReadOnlyList<TrueMarkAggregateCodeUsedInOtherOrder> AggregateCodes { get; }

		/// <summary>
		/// Групповые коды из <see cref="AggregateCodes"/>
		/// </summary>
		public IEnumerable<TrueMarkAggregateCodeUsedInOtherOrder> GroupCodes =>
			AggregateCodes.Where(x => x.Kind == TrueMarkAggregateCodeKind.Group);
	}
}
