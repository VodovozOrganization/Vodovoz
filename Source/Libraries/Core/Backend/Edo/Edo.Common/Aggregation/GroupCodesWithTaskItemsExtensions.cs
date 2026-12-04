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
	}
}
