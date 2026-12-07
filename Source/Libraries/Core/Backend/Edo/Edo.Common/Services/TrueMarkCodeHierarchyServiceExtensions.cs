using Edo.Common.Aggregation;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Errors;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;

namespace Edo.Common.Services
{
	/// <summary>
	/// Проверки кодов задачи ЭДО и их агрегатных кодов: использование в других заказах, сверка с ЧЗ
	/// </summary>
	public static class TrueMarkCodeHierarchyServiceExtensions
	{
		/// <summary>
		/// Проверяет коды, которые задача укажет (итоговый, если назначен, иначе отсканированный).
		/// Если хотя бы один использован в другом заказе - исключение с кодами и заказами
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="taskItems">Элементы задачи</param>
		/// <param name="orderId">Id заказа задачи</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <exception cref="CodeDuplicatedException">Код задачи использован в другом заказе</exception>
		public static async Task ThrowIfTaskCodesUsedInOtherOrdersAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IEnumerable<EdoTaskItem> taskItems,
			int orderId,
			CancellationToken cancellationToken)
		{
			if(trueMarkCodeHierarchyService is null)
			{
				throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
			}

			if(taskItems is null)
			{
				throw new ArgumentNullException(nameof(taskItems));
			}

			var codesUsage = await trueMarkCodeHierarchyService.GetCodesUsageInOtherOrdersAsync(
				unitOfWork,
				taskItems.GetCodesToSpecify(),
				Enumerable.Empty<TrueMarkIdentificationCode>(),
				new[] { orderId },
				cancellationToken);

			if(codesUsage.CodeUsages.Any())
			{
				var messages = codesUsage.CodeUsages.Values
					.Select(x => TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsedInOrder(
						x.Code.IdentificationCode,
						x.OrderId,
						x.ProductCodeId).Message);

				throw new CodeDuplicatedException(string.Join("; ", messages));
			}
		}

		/// <summary>
		/// Проверяет коды, которые задача укажет (итоговый, если назначен, иначе отсканированный),
		/// и сбрасывает использованные в другом заказе (см. <see cref="ResetCodesUsedInOtherOrders"/>)
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="taskItems">Элементы задачи</param>
		/// <param name="orderId">Id заказа задачи</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Использование сброшенных кодов в других заказах</returns>
		public static async Task<IReadOnlyList<TrueMarkCodeUsageInOtherOrder>> ResetTaskCodesUsedInOtherOrdersAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IEnumerable<EdoTaskItem> taskItems,
			int orderId,
			CancellationToken cancellationToken)
		{
			if(trueMarkCodeHierarchyService is null)
			{
				throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
			}

			if(taskItems is null)
			{
				throw new ArgumentNullException(nameof(taskItems));
			}

			var taskItemsList = taskItems.ToList();

			var codesUsage = await trueMarkCodeHierarchyService.GetCodesUsageInOtherOrdersAsync(
				unitOfWork,
				taskItemsList.GetCodesToSpecify(),
				Enumerable.Empty<TrueMarkIdentificationCode>(),
				new[] { orderId },
				cancellationToken);

			return taskItemsList.ResetCodesUsedInOtherOrders(codesUsage);
		}

		/// <summary>
		/// Сбрасывает коды задачи, использованные в другом заказе: итоговый код снимается,
		/// строка кода помечается дублем, дальше её заменит код из пула
		/// </summary>
		/// <param name="taskItems">Элементы задачи</param>
		/// <param name="codesUsage">Использование кодов в других заказах</param>
		/// <returns>Использование сброшенных кодов в других заказах</returns>
		public static IReadOnlyList<TrueMarkCodeUsageInOtherOrder> ResetCodesUsedInOtherOrders(
			this IEnumerable<EdoTaskItem> taskItems,
			TrueMarkCodesUsageInOtherOrders codesUsage)
		{
			if(taskItems is null)
			{
				throw new ArgumentNullException(nameof(taskItems));
			}

			if(codesUsage is null)
			{
				throw new ArgumentNullException(nameof(codesUsage));
			}

			var resetCodesUsages = new List<TrueMarkCodeUsageInOtherOrder>();

			foreach(var productCode in taskItems.Select(x => x.ProductCode).Where(x => x != null))
			{
				var code = productCode.ResultCode ?? productCode.SourceCode;

				if(code is null || !codesUsage.CodeUsages.TryGetValue(code.Id, out var usage))
				{
					continue;
				}

				productCode.ResultCode = null;
				productCode.Problem = ProductCodeProblem.Duplicate;
				productCode.SourceCodeStatus = SourceProductCodeStatus.Problem;

				resetCodesUsages.Add(usage);
			}

			return resetCodesUsages;
		}

		/// <summary>
		/// Переносит в поштучный подбор групповые коды, бутылка которых на любом уровне использована в другом заказе:
		/// убирает их из целого назначения, их элементы задачи возвращает в необработанные. Коды и связи не меняются
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="unprocessedTaskItems">Необработанные элементы задачи</param>
		/// <param name="orderId">Id заказа задачи</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Перенесённые групповые коды с использованием их бутылки в другом заказе</returns>
		public static async Task<IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder>>
			MoveGroupCodesWithBottlesInOtherOrdersToIndividualSelectionAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			List<EdoTaskItem> unprocessedTaskItems,
			int orderId,
			CancellationToken cancellationToken)
		{
			if(trueMarkCodeHierarchyService is null)
			{
				throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
			}

			if(groupCodesWithTaskItems is null)
			{
				throw new ArgumentNullException(nameof(groupCodesWithTaskItems));
			}

			if(!groupCodesWithTaskItems.Any())
			{
				return Array.Empty<TrueMarkAggregateCodeWithBottleInOtherOrder>();
			}

			var codesUsage = await trueMarkCodeHierarchyService.GetGroupCodesBottlesUsageInOtherOrdersAsync(
				unitOfWork,
				groupCodesWithTaskItems,
				orderId,
				cancellationToken);

			return groupCodesWithTaskItems.MoveGroupCodesWithBottlesInOtherOrdersToIndividualSelection(codesUsage, unprocessedTaskItems);
		}

		/// <summary>
		/// Проверяет групповые коды, которые задача укажет целиком. Если бутылка хотя бы одного из них на любом уровне
		/// использована в другом заказе - исключение с кодами упаковок и причиной. Коды и связи не меняются
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="groupCodesWithTaskItems">Групповые коды с элементами задачи</param>
		/// <param name="orderId">Id заказа задачи</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <exception cref="CodeDuplicatedException">Бутылка группового кода использована в другом заказе</exception>
		public static async Task ThrowIfGroupCodesHaveBottlesInOtherOrdersAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			int orderId,
			CancellationToken cancellationToken)
		{
			if(trueMarkCodeHierarchyService is null)
			{
				throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
			}

			if(groupCodesWithTaskItems is null)
			{
				throw new ArgumentNullException(nameof(groupCodesWithTaskItems));
			}

			if(!groupCodesWithTaskItems.Any())
			{
				return;
			}

			var codesUsage = await trueMarkCodeHierarchyService.GetGroupCodesBottlesUsageInOtherOrdersAsync(
				unitOfWork,
				groupCodesWithTaskItems,
				orderId,
				cancellationToken);

			var groupCodeIds = new HashSet<int>(groupCodesWithTaskItems.Keys.Select(x => x.Id));

			var messages = codesUsage.GroupCodesWithBottlesInOtherOrders
				.Where(x => groupCodeIds.Contains(x.Code.TrueMarkGroupCode.Id))
				.Select(x => $"Упаковка {x.DisplayCode}: {x.Usage.ToReason()}")
				.ToList();

			if(messages.Any())
			{
				throw new CodeDuplicatedException(string.Join("; ", messages));
			}
		}

		/// <summary>
		/// Проверяет результаты сверки агрегатных кодов с ЧЗ для документооборота, в котором связи кодов не меняются.
		/// Конфликт - непригодный агрегатный код, агрегатный код с вложенными кодами вне него и транспортный код, который
		/// нельзя указать целиком, если его корень указан в документе целиком. База не меняется
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="reconciliations">Результаты сверки агрегатных кодов</param>
		/// <param name="wholeDocumentRootTransportCodeIds">Id корневых транспортных кодов, указанных в документе целиком</param>
		/// <exception cref="TrueMarkAggregateCodeConflictException">Есть конфликты агрегатных кодов</exception>
		public static void ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			IReadOnlyCollection<int> wholeDocumentRootTransportCodeIds)
		{
			if(trueMarkCodeHierarchyService is null)
			{
				throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
			}

			if(reconciliations is null)
			{
				throw new ArgumentNullException(nameof(reconciliations));
			}

			if(wholeDocumentRootTransportCodeIds is null)
			{
				throw new ArgumentNullException(nameof(wholeDocumentRootTransportCodeIds));
			}

			var conflicts = reconciliations
				.Where(x => x.IsUnfit
					|| x.ChildrenToUnlink.Any()
					|| (x.IsExcludedFromDocument
						&& x.Code.IsTrueMarkTransportCode
						&& wholeDocumentRootTransportCodeIds.Contains(
							trueMarkCodeHierarchyService.GetParentGroupCode(unitOfWork, x.Code).TrueMarkTransportCode.Id)))
				.SelectMany(x => x.Reasons)
				.ToList();

			if(conflicts.Any())
			{
				throw new TrueMarkAggregateCodeConflictException(conflicts);
			}
		}

		private static Task<TrueMarkCodesUsageInOtherOrders> GetGroupCodesBottlesUsageInOtherOrdersAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IDictionary<TrueMarkGroupCode, IEnumerable<EdoTaskItem>> groupCodesWithTaskItems,
			int orderId,
			CancellationToken cancellationToken) =>
			trueMarkCodeHierarchyService.GetCodesUsageInOtherOrdersAsync(
				unitOfWork,
				Enumerable.Empty<TrueMarkIdentificationCode>(),
				groupCodesWithTaskItems.Values.SelectMany(x => x).Select(x => x.ProductCode.SourceCode),
				new[] { orderId },
				cancellationToken);

		/// <summary>
		/// Коды, которые укажут элементы задачи: итоговый, если назначен, иначе отсканированный
		/// </summary>
		/// <param name="taskItems">Элементы задачи</param>
		/// <returns>Коды элементов задачи</returns>
		public static IReadOnlyList<TrueMarkIdentificationCode> GetCodesToSpecify(this IEnumerable<EdoTaskItem> taskItems) =>
			taskItems
				.Select(x => x.ProductCode)
				.Where(x => x != null)
				.Select(x => x.ResultCode ?? x.SourceCode)
				.Where(x => x != null)
				.ToList();
	}
}
