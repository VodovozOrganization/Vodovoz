using QS.DomainModel.UoW;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Common.Services
{
	public interface ITrueMarkCodeHierarchyService
	{
		/// <summary>
		/// Удаляет агрегатные коды, указанные в документе: упаковки, указанные целиком (с вложенными упаковками),
		/// упаковки, с которыми ещё связаны указанные поштучно бутылки, и все паллеты над ними.
		/// Ссылки документов на удаляемые упаковки снимаются. Бутылки освобождаются.
		/// Соседние упаковки удаляемых паллет сохраняются со своими бутылками, снимается только их связь с паллетой
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="edoTaskId">Id задачи, документ которой обрабатывается</param>
		/// <param name="documentGroupCodes">Упаковки, указанные в документе целиком</param>
		/// <param name="documentIndividualCodes">Бутылки, указанные в документе поштучно</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task DeleteDocumentAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkGroupCode> documentGroupCodes,
			IEnumerable<TrueMarkIdentificationCode> documentIndividualCodes,
			CancellationToken cancellationToken);

		/// <summary>
		/// Дезагрегация связанных кодов (очистка parent кодов)
		/// </summary>
		/// <param name="anyCode">Любой из кодов честного знака</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task DisaggregateRelatedCodesAsync(IUnitOfWork unitOfWork, TrueMarkAnyCode anyCode, CancellationToken cancellationToken);
		TrueMarkAnyCode GetParentGroupCode(IUnitOfWork unitOfWork, TrueMarkAnyCode trueMarkAnyCode);

		/// <summary>
		/// Использование кодов и бутылок агрегатных кодов над кодами в других заказах по нашей базе.
		/// Код использован, если он итоговый код принятой или заменённой строки кода товара заказа не из числа своих.
		/// Код строки, заказ которой определить нельзя, считается использованным
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="codes">Коды, которые проверяются сами</param>
		/// <param name="aggregatedCodes">Коды, агрегатные коды над которыми проверяются на всех уровнях</param>
		/// <param name="ownOrderIds">Id своих заказов: их строки кодов не учитываются</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Занятые коды из <paramref name="codes"/> и занятые агрегатные коды</returns>
		Task<TrueMarkCodesUsageInOtherOrders> GetCodesUsageInOtherOrdersAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codes,
			IEnumerable<TrueMarkIdentificationCode> aggregatedCodes,
			IReadOnlyCollection<int> ownOrderIds,
			CancellationToken cancellationToken);
	}
}
