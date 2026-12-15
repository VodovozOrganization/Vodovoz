using Edo.Common.Aggregation;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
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
		/// <param name="taskItems">Элементы задачи</param>
		/// <param name="orderId">Id заказа задачи</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <exception cref="CodeDuplicatedException">Код задачи использован в другом заказе</exception>
		public static async Task ThrowIfTaskCodesUsedInOtherOrdersAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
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

			var codes = taskItems.GetCodesToSpecify();
			var codesUsage = await trueMarkCodeHierarchyService.GetCodesUsageInOtherOrdersAsync(codes, orderId, cancellationToken);

			var messages = codes
				.Select(x => x.Id)
				.Distinct()
				.Where(codesUsage.ContainsKey)
				.Select(x => codesUsage[x])
				.Select(x => TrueMarkCodeErrors.CreateTrueMarkCodeIsAlreadyUsedInOrder(
					x.Code.IdentificationCode,
					x.OrderId,
					x.ProductCodeId).Message)
				.ToList();

			if(messages.Any())
			{
				throw new CodeDuplicatedException(messages);
			}
		}

		/// <summary>
		/// Сбрасывает коды задачи, использованные в другом заказе: итоговый код снимается,
		/// строка кода помечается дублем, дальше её заменит код из пула
		/// </summary>
		/// <param name="taskItems">Элементы задачи</param>
		/// <param name="codesUsage">Использование кодов в других заказах по Id экземплярного кода</param>
		/// <returns>Использование сброшенных кодов в других заказах</returns>
		public static IReadOnlyList<TrueMarkResultCodeUsageNode> ResetCodesUsedInOtherOrders(
			this IEnumerable<EdoTaskItem> taskItems,
			IReadOnlyDictionary<int, TrueMarkResultCodeUsageNode> codesUsage)
		{
			if(taskItems is null)
			{
				throw new ArgumentNullException(nameof(taskItems));
			}

			if(codesUsage is null)
			{
				throw new ArgumentNullException(nameof(codesUsage));
			}

			var resetCodesUsages = new List<TrueMarkResultCodeUsageNode>();

			foreach(var productCode in taskItems.Select(x => x.ProductCode).Where(x => x != null))
			{
				var code = productCode.ResultCode ?? productCode.SourceCode;

				if(code is null || !codesUsage.TryGetValue(code.Id, out var usage))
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

			var aggregateCodesWithBottles = await trueMarkCodeHierarchyService.GetAggregateCodesWithBottlesInOtherOrdersAsync(
				unitOfWork,
				groupCodesWithTaskItems.Values.SelectMany(x => x).Select(x => x.ProductCode.SourceCode),
				orderId,
				cancellationToken);

			var groupCodeIds = new HashSet<int>(groupCodesWithTaskItems.Keys.Select(x => x.Id));

			var messages = aggregateCodesWithBottles
				.Where(x => x.Kind == TrueMarkAggregateCodeKind.Group && groupCodeIds.Contains(x.Code.TrueMarkGroupCode.Id))
				.Select(x => $"Упаковка {x.DisplayCode}: {x.Usage.ToReason()}")
				.ToList();

			if(messages.Any())
			{
				throw new CodeDuplicatedException(messages);
			}
		}

		/// <summary>
		/// Сверяет с ЧЗ агрегатные коды над кодами задачи для документооборота, в котором связи кодов не меняются.
		/// Если агрегатных кодов нет, в ЧЗ не обращается
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="taskItems">Элементы задачи</param>
		/// <param name="statusProvider">Статусы кодов элементов задачи в ЧЗ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результаты сверки агрегатных кодов</returns>
		/// <exception cref="TrueMarkAggregateCodeConflictException">Есть конфликты агрегатных кодов</exception>
		public static async Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesWithoutLinkChangesAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IUnitOfWork unitOfWork,
			IEnumerable<EdoTaskItem> taskItems,
			EdoTaskItemTrueMarkStatusProvider statusProvider,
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

			if(statusProvider is null)
			{
				throw new ArgumentNullException(nameof(statusProvider));
			}

			var aggregateCodes = trueMarkCodeHierarchyService.GetAggregateCodesContaining(unitOfWork, taskItems.GetCodesToSpecify());

			if(!aggregateCodes.Any())
			{
				return Array.Empty<TrueMarkAggregateCodeReconciliation>();
			}

			var reconciliations = await trueMarkCodeHierarchyService.ReconcileAggregateCodesAsync(
				aggregateCodes,
				await statusProvider.GetItemsStatusesAsync(cancellationToken),
				cancellationToken);

			reconciliations.ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(Array.Empty<int>());

			return reconciliations;
		}

		/// <summary>
		/// Проверяет результаты сверки агрегатных кодов с ЧЗ для документооборота, в котором связи кодов не меняются.
		/// Конфликт - непригодный агрегатный код, агрегатный код с вложенными кодами вне него и транспортный код, который
		/// нельзя указать целиком, если он указан в документе целиком. База не меняется
		/// </summary>
		/// <param name="reconciliations">Результаты сверки агрегатных кодов</param>
		/// <param name="wholeDocumentRootTransportCodeIds">Id корневых транспортных кодов, указанных в документе целиком</param>
		/// <exception cref="TrueMarkAggregateCodeConflictException">Есть конфликты агрегатных кодов</exception>
		public static void ThrowIfAggregateCodesCannotBeUsedWithoutLinkChanges(
			this IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			IReadOnlyCollection<int> wholeDocumentRootTransportCodeIds)
		{
			if(reconciliations is null)
			{
				throw new ArgumentNullException(nameof(reconciliations));
			}

			if(wholeDocumentRootTransportCodeIds is null)
			{
				throw new ArgumentNullException(nameof(wholeDocumentRootTransportCodeIds));
			}

			reconciliations
				.Where(x => x.IsUnfit
					|| x.ChildrenToUnlink.Any()
					|| (x.CannotBeSpecifiedWhole
						&& x.Code.IsTrueMarkTransportCode
						&& wholeDocumentRootTransportCodeIds.Contains(x.Code.TrueMarkTransportCode.Id)))
				.ThrowIfAnyConflict();
		}

		/// <summary>
		/// Сверяет групповые коды с ЧЗ с проверкой владельца раньше состава, не меняя базу
		/// </summary>
		/// <param name="trueMarkCodeHierarchyService">Сервис иерархии кодов</param>
		/// <param name="groupCodes">Групповые коды</param>
		/// <param name="statusProvider">Статусы кодов элементов задачи в ЧЗ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результаты сверки групповых кодов</returns>
		public static async Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileGroupCodesAsync(
			this ITrueMarkCodeHierarchyService trueMarkCodeHierarchyService,
			IEnumerable<TrueMarkGroupCode> groupCodes,
			EdoTaskItemTrueMarkStatusProvider statusProvider,
			CancellationToken cancellationToken)
		{
			if(trueMarkCodeHierarchyService is null)
			{
				throw new ArgumentNullException(nameof(trueMarkCodeHierarchyService));
			}

			if(groupCodes is null)
			{
				throw new ArgumentNullException(nameof(groupCodes));
			}

			if(statusProvider is null)
			{
				throw new ArgumentNullException(nameof(statusProvider));
			}

			var aggregateCodes = groupCodes
				.Select(x => (TrueMarkAnyCode)x)
				.ToList();

			if(!aggregateCodes.Any())
			{
				return Array.Empty<TrueMarkAggregateCodeReconciliation>();
			}

			return await trueMarkCodeHierarchyService.ReconcileAggregateCodesAsync(
				aggregateCodes,
				await statusProvider.GetItemsStatusesAsync(cancellationToken),
				true,
				cancellationToken);
		}

		/// <summary>
		/// Проверяет, что все сверенные агрегатные коды можно указать в документе целиком, не меняя их связи
		/// </summary>
		/// <param name="reconciliations">Результаты сверки агрегатных кодов</param>
		/// <exception cref="TrueMarkAggregateCodeConflictException">Есть конфликты агрегатных кодов</exception>
		public static void ThrowIfAnyCannotBeSpecifiedWholeWithoutLinkChanges(
			this IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations)
		{
			if(reconciliations is null)
			{
				throw new ArgumentNullException(nameof(reconciliations));
			}

			reconciliations
				.Where(x => !x.CanBeSpecifiedWholeWithoutLinkChanges)
				.ThrowIfAnyConflict();
		}

		private static void ThrowIfAnyConflict(this IEnumerable<TrueMarkAggregateCodeReconciliation> conflictingReconciliations)
		{
			var conflicts = conflictingReconciliations
				.SelectMany(x =>
				{
					var kindName = x.Code.IsTrueMarkTransportCode ? "Паллета" : "Упаковка";

					return x.Reasons.Select(reason => $"{kindName} {x.DisplayCode}: {reason}");
				})
				.ToList();

			if(conflicts.Any())
			{
				throw new TrueMarkAggregateCodeConflictException(conflicts);
			}
		}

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
