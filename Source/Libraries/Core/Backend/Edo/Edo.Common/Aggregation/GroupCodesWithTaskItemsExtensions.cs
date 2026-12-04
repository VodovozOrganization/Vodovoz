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
		/// Перенести групповые коды в поштучный подбор: убрать их из целого назначения,
		/// их элементы задачи вернуть в необработанные. Коды и связи не меняются
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="groupCodeIds">Id переносимых групповых кодов</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <returns>Перенесённые групповые коды</returns>
		public static IReadOnlyList<TrueMarkGroupCode> MoveGroupCodesToIndividualSelection(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			IEnumerable<int> groupCodeIds,
			List<EdoTaskItem> unprocessedTaskItems)
		{
			var movedIds = new HashSet<int>(groupCodeIds);

			var movedGroupCodes = groupCodesWithTaskItems.Keys
				.Where(x => movedIds.Contains(x.Id))
				.ToList();

			foreach(var groupCode in movedGroupCodes)
			{
				unprocessedTaskItems.AddRange(groupCodesWithTaskItems[groupCode]);
				groupCodesWithTaskItems.Remove(groupCode);
			}

			return movedGroupCodes;
		}

		/// <summary>
		/// Перенести в поштучный подбор групповые коды, бутылка которых использована в другом заказе:
		/// убрать их из целого назначения, их элементы задачи вернуть в необработанные. Коды и связи не меняются
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="codesUsage">Использование кодов в других заказах</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <returns>Перенесённые групповые коды с использованием их бутылки в другом заказе</returns>
		public static IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder> MoveGroupCodesWithBottlesInOtherOrdersToIndividualSelection(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			TrueMarkCodesUsageInOtherOrders codesUsage,
			List<EdoTaskItem> unprocessedTaskItems)
		{
			var groupCodesWithBottlesInOtherOrders = codesUsage.GroupCodesWithBottlesInOtherOrders.ToList();

			var movedGroupCodeIds = new HashSet<int>(groupCodesWithTaskItems
				.MoveGroupCodesToIndividualSelection(
					groupCodesWithBottlesInOtherOrders.Select(x => x.Code.TrueMarkGroupCode.Id),
					unprocessedTaskItems)
				.Select(x => x.Id));

			return groupCodesWithBottlesInOtherOrders
				.Where(x => movedGroupCodeIds.Contains(x.Code.TrueMarkGroupCode.Id))
				.ToList();
		}
	}
}
