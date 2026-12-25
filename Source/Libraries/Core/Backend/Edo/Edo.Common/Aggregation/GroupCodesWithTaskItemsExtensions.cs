using Edo.Common.Services;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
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
		/// Перенести в поштучный подбор групповые коды, указанные в действующих документах других задач
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="edoTask">Задача, которая подбирает коды</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <param name="trueMarkCodeRepository">Репозиторий кодов</param>
		/// <param name="logger">Логгер</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Перенесённые групповые коды</returns>
		public static async Task<IReadOnlyList<TrueMarkGroupCode>> MoveGroupCodesInActiveDocumentsToIndividualSelectionAsync(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			OrderEdoTask edoTask,
			List<EdoTaskItem> unprocessedTaskItems,
			ITrueMarkCodeRepository trueMarkCodeRepository,
			ILogger logger,
			CancellationToken cancellationToken)
		{
			var groupCodesInActiveDocuments = await trueMarkCodeRepository.GetGroupCodesInActiveEdoDocumentsAsync(
				groupCodesWithTaskItems.Keys.Select(x => x.Id).ToArray(),
				edoTask.Id,
				cancellationToken);

			var movedGroupCodes = groupCodesWithTaskItems.MoveGroupCodesToIndividualSelection(
				groupCodesInActiveDocuments.Select(x => x.GroupCodeId),
				unprocessedTaskItems);

			foreach(var groupCode in movedGroupCodes)
			{
				var blockingEdoTaskId = groupCodesInActiveDocuments.First(x => x.GroupCodeId == groupCode.Id).EdoTaskId;

				logger.LogInformation(
					"Упаковка {AggregateCode} не идёт целиком в документ задачи {EdoTaskId} заказа {OrderId}: "
						+ "указана в действующем документе задачи {BlockingEdoTaskId}",
					groupCode.IdentificationCode,
					edoTask.Id,
					edoTask.FormalEdoRequest.Order.Id,
					blockingEdoTaskId);
			}

			return movedGroupCodes;
		}

		/// <summary>
		/// Проверить, что групповые коды не указаны в действующих документах других задач
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="edoTask">Задача, которая подбирает коды</param>
		/// <param name="trueMarkCodeRepository">Репозиторий кодов</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <exception cref="CodeDuplicatedException">Групповой код указан в действующем документе другой задачи</exception>
		public static async Task ThrowIfGroupCodesInActiveDocumentsAsync(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			OrderEdoTask edoTask,
			ITrueMarkCodeRepository trueMarkCodeRepository,
			CancellationToken cancellationToken)
		{
			var groupCodesInActiveDocuments = await trueMarkCodeRepository.GetGroupCodesInActiveEdoDocumentsAsync(
				groupCodesWithTaskItems.Keys.Select(x => x.Id).ToArray(),
				edoTask.Id,
				cancellationToken);

			var messages = groupCodesWithTaskItems.Keys
				.Join(
					groupCodesInActiveDocuments,
					groupCode => groupCode.Id,
					usage => usage.GroupCodeId,
					(groupCode, usage) => $"Упаковка {groupCode.IdentificationCode} указана в документе задачи {usage.EdoTaskId}")
				.ToList();

			if(messages.Any())
			{
				throw new CodeDuplicatedException(messages);
			}
		}

		/// <summary>
		/// Перенести в поштучный подбор групповые коды, бутылка которых использована в другом заказе:
		/// убрать их из целого назначения, их элементы задачи вернуть в необработанные. Коды и связи не меняются
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="aggregateCodesWithBottles">Агрегатные коды, бутылка которых использована в другом заказе</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <returns>Перенесённые групповые коды с использованием их бутылки в другом заказе</returns>
		public static IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder> MoveGroupCodesWithBottlesInOtherOrdersToIndividualSelection(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			IEnumerable<TrueMarkAggregateCodeWithBottleInOtherOrder> aggregateCodesWithBottles,
			List<EdoTaskItem> unprocessedTaskItems)
		{
			var groupCodesWithBottlesInOtherOrders = aggregateCodesWithBottles
				.Where(x => x.Kind == TrueMarkAggregateCodeKind.Group)
				.ToList();

			var movedGroupCodeIds = new HashSet<int>(groupCodesWithTaskItems
				.MoveGroupCodesToIndividualSelection(
					groupCodesWithBottlesInOtherOrders.Select(x => x.Code.TrueMarkGroupCode.Id),
					unprocessedTaskItems)
				.Select(x => x.Id));

			return groupCodesWithBottlesInOtherOrders
				.Where(x => movedGroupCodeIds.Contains(x.Code.TrueMarkGroupCode.Id))
				.ToList();
		}

		/// <summary>
		/// Перенести в поштучный подбор групповые коды без кода проверки:
		/// убрать их из целого назначения, их элементы задачи вернуть в необработанные. Коды и связи не меняются
		/// </summary>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <returns>Перенесённые групповые коды</returns>
		public static IReadOnlyList<TrueMarkGroupCode> MoveGroupCodesWithoutCheckCodeToIndividualSelection(
			this IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			List<EdoTaskItem> unprocessedTaskItems)
		{
			var groupCodeIdsWithoutCheckCode = groupCodesWithTaskItems.Keys
				.Where(x => !TrueMarkCodeHelper.HasCheckCode(x.CheckCodeKey, x.CheckCodeValue))
				.Select(x => x.Id)
				.ToList();

			return groupCodesWithTaskItems.MoveGroupCodesToIndividualSelection(groupCodeIdsWithoutCheckCode, unprocessedTaskItems);
		}
	}
}
