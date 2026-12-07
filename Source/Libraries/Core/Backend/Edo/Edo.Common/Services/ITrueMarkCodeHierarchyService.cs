using Edo.Common.Aggregation;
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
		/// Агрегатные коды на всех уровнях над кодами по текущим связям в нашей базе, без повторов
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="codes">Экземплярные коды</param>
		/// <returns>Групповые и транспортные коды, в составе которых есть хотя бы один из кодов</returns>
		IReadOnlyList<TrueMarkAnyCode> GetAggregateCodesContaining(IUnitOfWork unitOfWork, IEnumerable<TrueMarkIdentificationCode> codes);

		/// <summary>
		/// Сверяет агрегатные коды с ЧЗ одним запросом: статус, состав и владелец. База не меняется
		/// </summary>
		/// <param name="aggregateCodes">Групповые и транспортные коды</param>
		/// <param name="itemsStatuses">Уже полученные статусы кодов элементов задачи по коду</param>
		/// <param name="sellerInn">ИНН организации-продавца документа</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результаты сверки агрегатных кодов</returns>
		/// <exception cref="EdoException">ЧЗ не ответил или вернул ошибку</exception>
		Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesAsync(
			IEnumerable<TrueMarkAnyCode> aggregateCodes,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			string sellerInn,
			CancellationToken cancellationToken);

		/// <summary>
		/// Приводит нашу базу к результатам сверки с ЧЗ: непригодные агрегатные коды удаляет, кроме групповых кодов
		/// в действующих документах других задач, вложенные коды, которые по ЧЗ числятся вне агрегатного кода, отвязывает.
		/// Соседние коды не меняются
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="reconciliations">Результаты сверки агрегатных кодов</param>
		/// <param name="requestingTaskId">Id задачи, которая подбирает коды</param>
		/// <param name="orderId">Id заказа задачи</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Что нельзя указать в документе целиком</returns>
		Task<TrueMarkAggregateCodesReconciliationApplyResult> ApplyAggregateCodesReconciliationAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkAggregateCodeReconciliation> reconciliations,
			int requestingTaskId,
			int? orderId,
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
