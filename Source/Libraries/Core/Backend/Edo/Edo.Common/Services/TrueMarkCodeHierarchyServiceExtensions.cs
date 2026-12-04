using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Errors;

namespace Edo.Common.Services
{
	/// <summary>
	/// Проверки кодов задачи ЭДО через сервис иерархии кодов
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

			var codes = taskItems
				.Select(x => x.ProductCode)
				.Where(x => x != null)
				.Select(x => x.ResultCode ?? x.SourceCode)
				.Where(x => x != null)
				.ToList();

			var codesUsage = await trueMarkCodeHierarchyService.GetCodesUsageInOtherOrdersAsync(
				unitOfWork,
				codes,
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
	}
}
