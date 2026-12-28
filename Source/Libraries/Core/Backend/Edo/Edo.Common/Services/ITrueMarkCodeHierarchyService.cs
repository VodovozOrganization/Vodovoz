using Edo.Common.Aggregation;
using QS.DomainModel.UoW;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Common.Services
{
	public interface ITrueMarkCodeHierarchyService
	{
		/// <summary>
		/// Удаляет агрегатные коды, указанные в документе: упаковки, указанные целиком,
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
		/// Удаляет упаковки и паллеты, в которые вложены коды, со снятием всех их связей и ссылок документов на удаляемые упаковки,
		/// соседние упаковки удаляемых паллет сохраняют свой состав
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="edoTaskId">Id задачи, коды которой обрабатываются</param>
		/// <param name="codes">Экземплярные коды</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task DeleteParentAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkIdentificationCode> codes,
			CancellationToken cancellationToken);

		/// <summary>
		/// Снимает связи экземплярных кодов с их групповыми и транспортными кодами, записи агрегатных кодов сохраняются.
		/// Соседние групповые коды сохраняют свой состав, снимается только их связь с транспортным кодом
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="edoTaskId">Id задачи, коды которой обрабатываются</param>
		/// <param name="codes">Экземплярные коды</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task UnlinkAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkIdentificationCode> codes,
			CancellationToken cancellationToken);

		/// <summary>
		/// Расформировывает агрегатные коды над кодами документа, не меняя состав соседних групповых кодов
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="edoTaskId">Id задачи, коды которой обрабатываются</param>
		/// <param name="groupCodes">Групповые коды, указанные в документе целиком</param>
		/// <param name="individualCodes">Экземплярные коды, указанные в документе поштучно</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task UnlinkParentAggregateCodesAsync(
			IUnitOfWork unitOfWork,
			int edoTaskId,
			IEnumerable<TrueMarkGroupCode> groupCodes,
			IEnumerable<TrueMarkIdentificationCode> individualCodes,
			CancellationToken cancellationToken);

		/// <summary>
		/// Агрегатные коды на всех уровнях над кодами по текущим связям в нашей базе, без повторов
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="codes">Экземплярные коды</param>
		/// <returns>Групповые и транспортные коды, в составе которых есть хотя бы один из кодов</returns>
		IReadOnlyList<TrueMarkAnyCode> GetAggregateCodesContaining(IUnitOfWork unitOfWork, IEnumerable<TrueMarkIdentificationCode> codes);

		/// <summary>
		/// Сверяет агрегатные коды с ЧЗ одним запросом: статус, состав и владелец - любая из наших организаций. База не меняется
		/// </summary>
		/// <param name="aggregateCodes">Групповые и транспортные коды</param>
		/// <param name="itemsStatuses">Уже полученные статусы кодов элементов задачи по коду</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результаты сверки агрегатных кодов</returns>
		/// <exception cref="EdoException">ЧЗ не ответил или вернул ошибку</exception>
		Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesAsync(
			IEnumerable<TrueMarkAnyCode> aggregateCodes,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			CancellationToken cancellationToken);

		/// <summary>
		/// Сверяет агрегатные коды с ЧЗ одним запросом с выбором порядка проверок, не меняя базу
		/// </summary>
		/// <param name="aggregateCodes">Групповые и транспортные коды</param>
		/// <param name="itemsStatuses">Уже полученные статусы кодов элементов задачи по коду</param>
		/// <param name="isOwnerCheckedFirst">Владелец проверяется раньше состава</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результаты сверки агрегатных кодов</returns>
		/// <exception cref="EdoException">ЧЗ не ответил или вернул ошибку</exception>
		Task<IReadOnlyList<TrueMarkAggregateCodeReconciliation>> ReconcileAggregateCodesAsync(
			IEnumerable<TrueMarkAnyCode> aggregateCodes,
			IDictionary<string, EdoTaskItemTrueMarkStatus> itemsStatuses,
			bool isOwnerCheckedFirst,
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
		/// Отклоняет коды маркировки задачи ЭДО при её отмене и очищает итоговые коды
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="orderTask">Задача ЭДО по заказу</param>
		/// <param name="cancellationToken">Токен отмены</param>
		Task RejectTaskProductCodesAsync(
			IUnitOfWork unitOfWork,
			OrderEdoTask orderTask,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Использование кодов в других заказах по нашей базе.
		/// Код использован, если он итоговый код принятой или заменённой строки кода товара другого заказа.
		/// Код строки, заказ которой определить нельзя, считается использованным
		/// </summary>
		/// <param name="codes">Экземплярные коды</param>
		/// <param name="orderId">Id заказа, строки кодов которого не учитываются</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Использование кодов в других заказах по Id экземплярного кода</returns>
		Task<IReadOnlyDictionary<int, TrueMarkResultCodeUsageNode>> GetCodesUsageInOtherOrdersAsync(
			IEnumerable<TrueMarkIdentificationCode> codes,
			int orderId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Агрегатные коды на всех уровнях над кодами, бутылка которых использована в другом заказе по нашей базе
		/// </summary>
		/// <param name="unitOfWork">Единица работы</param>
		/// <param name="codes">Экземплярные коды</param>
		/// <param name="orderId">Id заказа, строки кодов которого не учитываются</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Групповые и транспортные коды с первой найденной бутылкой другого заказа</returns>
		Task<IReadOnlyList<TrueMarkAggregateCodeWithBottleInOtherOrder>> GetAggregateCodesWithBottlesInOtherOrdersAsync(
			IUnitOfWork unitOfWork,
			IEnumerable<TrueMarkIdentificationCode> codes,
			int orderId,
			CancellationToken cancellationToken);
	}
}
