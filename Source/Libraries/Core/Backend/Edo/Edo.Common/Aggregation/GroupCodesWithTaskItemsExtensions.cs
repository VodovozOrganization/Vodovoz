using Edo.Common.Services;
using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Common.Aggregation
{
	/// <summary>
	/// Работа с групповыми кодами и их элементами задачи при подборе кодов
	/// </summary>
	public static class GroupCodesWithTaskItemsExtensions
	{
		/// <summary>
		/// Исключить групповые коды из подбора, их элементы задачи вернуть в необработанные
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="groupCodeIds">Id исключаемых групповых кодов</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <returns>Исключённые групповые коды</returns>
		public static IReadOnlyList<TrueMarkGroupCode> ExcludeGroupCodes(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			IEnumerable<int> groupCodeIds,
			List<EdoTaskItem> unprocessedTaskItems)
		{
			var excludedIds = new HashSet<int>(groupCodeIds);

			var excludedGroupCodes = groupCodesWithTaskItems.Keys
				.Where(x => excludedIds.Contains(x.Id))
				.ToList();

			foreach(var groupCode in excludedGroupCodes)
			{
				unprocessedTaskItems.AddRange(groupCodesWithTaskItems[groupCode]);
				groupCodesWithTaskItems.Remove(groupCode);
			}

			return excludedGroupCodes;
		}

		/// <summary>
		/// Исключить из подбора групповые коды, бутылка которых использована в другом заказе,
		/// их элементы задачи вернуть в необработанные. Связи кодов не меняются
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="codesUsage">Использование кодов в других заказах</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <returns>Исключённые групповые коды с использованием их бутылки в другом заказе</returns>
		public static IReadOnlyList<TrueMarkAggregateCodeUsedInOtherOrder> ExcludeGroupCodesUsedInOtherOrders(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			TrueMarkCodesUsageInOtherOrders codesUsage,
			List<EdoTaskItem> unprocessedTaskItems)
		{
			var groupCodesUsedInOtherOrders = codesUsage.GroupCodes.ToList();

			var excludedGroupCodeIds = new HashSet<int>(groupCodesWithTaskItems
				.ExcludeGroupCodes(groupCodesUsedInOtherOrders.Select(x => x.Code.TrueMarkGroupCode.Id), unprocessedTaskItems)
				.Select(x => x.Id));

			return groupCodesUsedInOtherOrders
				.Where(x => excludedGroupCodeIds.Contains(x.Code.TrueMarkGroupCode.Id))
				.ToList();
		}
	}
}
