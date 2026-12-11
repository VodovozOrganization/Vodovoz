using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Domain.Orders;

namespace Vodovoz.EntityRepositories.TrueMark
{
	public interface ITrueMarkRepository
	{
		/// <summary>Возвращает элементы других задач ЭДО, использующие физические коды.</summary>
		/// <param name="uow">UOW.</param>
		/// <param name="taskId">Исключаемая задача.</param>
		/// <param name="codeIds">Номера физических кодов.</param>
		/// <returns>Элементы других задач, ссылающиеся на исходные или итоговые коды.</returns>
		IList<EdoTaskItem> GetItemsUsingCodesInOtherEdoTasks(IUnitOfWork uow, int taskId, IEnumerable<int> codeIds);
		
		Task<IEnumerable<TrueMarkIdentificationCode>> LoadIdentificationCodes(List<int> codeIds, CancellationToken cancellationToken);

		ISet<string> GetAllowedCodeOwnersInn();

		ISet<string> GetAllowedCodeOwnersGtins();

		IEnumerable<TrueMarkIdentificationCode> GetTrueMarkCodeDuplicates(IUnitOfWork uow, string gtin, string serialNumber, string checkCodeValue);

		/// <summary>
		/// Получить все значения Gtin в базе с названиями номенклатур
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="cancellationToken">CancellationToken</param>
		/// <returns>Словарь. Ключ - gtin, значение - список названий номенклатур с данным gtin</returns>
		Task<IDictionary<string, List<string>>> GetGtinsNomenclatureData(IUnitOfWork uow, CancellationToken cancellationToken);

		/// <summary>
		/// Получить количество товаров, проданных за предыдущий день, по GTIN
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="cancellationToken">CancellationToken</param>
		/// <returns>Словарь. Ключ - gtin, значение - количество единиц товаров с данным gtin
		/// всего и по заказам с задачей оформления чека</returns>
		Task<IDictionary<string, (int Total, int ForReceipts)>> GetSoldYesterdayGtinsCount(
			IUnitOfWork uow,
			CancellationToken cancellationToken);

		/// <summary>
		/// Получить количество кодов, отсутствующих в пуле, по GTIN
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="openPeriodStart">Начало открытого бухгалтерского периода, граница включается</param>
		/// <param name="cancellationToken">CancellationToken</param>
		/// <returns>Словарь. Ключ - gtin, значение - количество кодов с данным gtin
		/// всего и по задачам оформления чека</returns>
		Task<IDictionary<string, (int Total, int ForReceipts)>> GetMissingCodesCount(
			IUnitOfWork uow,
			DateTime openPeriodStart,
			CancellationToken cancellationToken);

		/// <summary>
		/// Проверяет, сохранён ли уже код TrueMark в базе
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="trueMarkAnyCode">Код ЧЗ</param>
		/// <returns>Результат проверки</returns>
		bool IsTrueMarkAnyCodeAlreadySaved(IUnitOfWork uow, TrueMarkAnyCode trueMarkAnyCode);

		/// <summary>
		/// Возвращает транспортные коды маркировки
		/// </summary>
		IEnumerable<TrueMarkTransportCode> GetTransportCodes(IUnitOfWork uow, IEnumerable<int> transportCodeIds);

		/// <summary>
		/// Возвращает групповые коды маркировки
		/// </summary>
		IEnumerable<TrueMarkGroupCode> GetGroupCodes(IUnitOfWork uow, IEnumerable<int> groupCodeIds);

		/// <summary>
		/// Возвращает коды маркировки для заказа,
		/// которые были добавлены складом в документе погрузки автомобиля.
		/// </summary>
		/// <param name="uow">UOW.</param>
		/// <param name="orderId">Номер заказа для просмотра без выбранной задачи.</param>
		/// <param name="edoTaskId">Номер задачи ЭДО; при наличии выбираются только её коды.</param>
		/// <returns>Коды выбранной задачи или заказа.</returns>
		IEnumerable<CarLoadDocumentItemTrueMarkProductCode> GetCodesFromWarehouseByOrder(IUnitOfWork uow, int orderId, int? edoTaskId = null);

		/// <summary>
		/// Возвращает коды маркировки для заказа,
		/// которые были добавлены из маршрутного листа водителем.
		/// </summary>
		/// <param name="uow">UOW.</param>
		/// <param name="orderId">Номер заказа для просмотра без выбранной задачи.</param>
		/// <param name="edoTaskId">Номер задачи ЭДО; при наличии выбираются только её коды.</param>
		/// <returns>Коды выбранной задачи или заказа.</returns>
		IEnumerable<RouteListItemTrueMarkProductCode> GetCodesFromDriverByOrder(IUnitOfWork uow, int orderId, int? edoTaskId = null);

		/// <summary>
		/// Возвращает коды маркировки для заказа,
		/// которые были добавлены из самовывоза.
		/// </summary>
		/// <param name="uow">UOW.</param>
		/// <param name="orderId">Номер заказа для просмотра без выбранной задачи.</param>
		/// <param name="edoTaskId">Номер задачи ЭДО; при наличии выбираются только её коды.</param>
		/// <returns>Коды выбранной задачи или заказа.</returns>
		IEnumerable<SelfDeliveryDocumentItemTrueMarkProductCode> GetCodesFromSelfdeliveryByOrder(IUnitOfWork uow, int orderId, int? edoTaskId = null);

		/// <summary>
		/// Возвращает коды маркировки для заказа, 
		/// которые были добавлены из пула в виду отсутствия 
		/// кодов из других источников (склад, водитель, самовывоз).
		/// </summary>
		/// <param name="uow">UOW.</param>
		/// <param name="orderId">Номер заказа для просмотра без выбранной задачи.</param>
		/// <param name="edoTaskId">Номер задачи ЭДО; при наличии выбираются только её коды.</param>
		/// <returns>Коды выбранной задачи или заказа.</returns>
		IEnumerable<AutoTrueMarkProductCode> GetCodesFromPoolByOrder(IUnitOfWork uow, int orderId, int? edoTaskId = null);

		/// <summary>
		/// Возвращает переотправленные коды маркировки заказа.
		/// </summary>
		/// <param name="uow">Unit of Work</param>
		/// <param name="orderId">Номер заказа</param>
		/// <param name="edoTaskId">Номер задачи ЭДО; без него применяется выборка по заказу.</param>
		/// <returns>Коды выбранной задачи; при выборке по заказу исключаются возвращённые в пул.</returns>
		IEnumerable<ResentTrueMarkProductCode> GetResentCodesByOrder(IUnitOfWork uow, int orderId, int? edoTaskId = null);

		/// <summary>
		/// Возвращает отклоненные коды маркировки, принадлежащие заказу по источнику кода.
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="orderId">Номер заказа</param>
		/// <returns>Список отклоненных кодов товара</returns>
		IList<TrueMarkProductCode> GetRejectedProductCodesByOrder(IUnitOfWork uow, int orderId);

		/// <summary>
		/// Возвращает автоматические и переотправленные коды ручных ЭДО-заявок заказа по GTIN.
		/// </summary>
		/// <param name="uow">Unit of Work</param>
		/// <param name="orderId">Номер заказа</param>
		/// <param name="gtin">GTIN кода</param>
		/// <param name="sourceCodeStatuses">Статусы исходного кода</param>
		/// <param name="problem">Проблема кода</param>
		/// <returns>Коды ручных ЭДО-заявок для проверки повторного использования</returns>
		IList<TrueMarkProductCode> GetReusableProductCodesByManualEdoRequests(
			IUnitOfWork uow,
			int orderId,
			string gtin,
			SourceProductCodeStatus[] sourceCodeStatuses,
			ProductCodeProblem problem);

		/// <summary>
		/// Возвращает коды товара, в которых указаны переданные идентификационные коды.
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="identificationCodeIds">Идентификаторы кодов идентификации</param>
		/// <param name="excludedProductCodeIds">Идентификаторы кодов товара, которые нужно исключить из поиска</param>
		/// <returns>Список кодов товара</returns>
		IList<TrueMarkProductCode> GetProductCodesByIdentificationCodeIds(
			IUnitOfWork uow,
			HashSet<int> identificationCodeIds,
			HashSet<int> excludedProductCodeIds);

		/// <summary>
		/// Возвращает идентификаторы исходных кодов отклоненных кодов товара без результирующего кода.
		/// </summary>
		/// <param name="uow">Unit of Work</param>
		/// <param name="identificationCodeIds">Идентификаторы исходных кодов</param>
		/// <param name="orderStatus">Статус заказа, которому принадлежат коды</param>
		/// <returns>Множество идентификаторов исходных кодов</returns>
		HashSet<int> GetRejectedIdentificationCodeIds(
			IUnitOfWork uow,
			int[] identificationCodeIds,
			OrderStatus orderStatus);

		/// <summary>
		/// Возвращает количество привязанных кодов товара по строкам заказа.
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="orderItemIds">Идентификаторы строк заказа</param>
		/// <returns>Словарь. Ключ - идентификатор строки заказа, значение - количество кодов товара</returns>
		IDictionary<int, int> GetProductCodesCountByOrderItems(IUnitOfWork uow, IEnumerable<int> orderItemIds);

		/// <summary>
		/// Возвращает кол-во кодов маркировки требуемое в заказе
		/// </summary>
		int GetCodesRequiredByOrder(IUnitOfWork uow, int orderId);

		/// <summary>
		/// Возвращает использованные коды ЧЗ товара в которых идентификационный код совпадает с добавляемым промежуточным кодов
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="stagingTrueMarkCode">Код ЧЗ для промежуточного хранения</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Список кодов ЧЗ товаров</returns>
		Task<IEnumerable<TrueMarkProductCode>> GetUsedTrueMarkProductCodeByStagingTrueMarkCode(IUnitOfWork uow, StagingTrueMarkCode stagingTrueMarkCode, CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает номер заказа по коду товара Честного Знака
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="trueMarkProductCode">Код ЧЗ товара</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Номер заказа</returns>
		Task<int?> GetOrderIdByTrueMarkProductCode(IUnitOfWork uow, TrueMarkProductCode trueMarkProductCode, CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает номер заказа по коду товара Честного Знака (синхронно, для десктопа)
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="trueMarkProductCode">Код ЧЗ товара</param>
		/// <returns>Номер заказа</returns>
		int? GetOrderIdByTrueMarkProductCode(IUnitOfWork uow, TrueMarkProductCode trueMarkProductCode);

		/// <summary>
		/// Возвращает все коды ЧЗ для промежуточного хранения, добавленные для заказа
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="orderId">Номер заказа</param>
		/// <returns></returns>
		IList<StagingTrueMarkCode> GetAllStagingCodesByOrderId(IUnitOfWork uow, int orderId);

		/// <summary>
		/// Возвращает уже добавленные дубли кода ЧЗ для промежуточного хранения
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="stagingTrueMarkCode">Код ЧЗ для промежуточного хранения</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns></returns>
		Task<IEnumerable<StagingTrueMarkCode>> GetUsedTrueMarkStagingCodeByStagingTrueMarkCode(IUnitOfWork uow, StagingTrueMarkCode stagingTrueMarkCode, CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает номер заказа, в котором использовался код ЧЗ для промежуточного хранения
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="stagingTrueMarkCode">Код ЧЗ для промежуточного хранения</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns></returns>
		Task<int?> GetOrderIdByStagingCode(IUnitOfWork uow, StagingTrueMarkCode stagingTrueMarkCode, CancellationToken cancellationToken);


		IEnumerable<ManualTrueMarkProductCode> GetManualCodesByOrder(IUnitOfWork uow, int orderId);

		/// <summary>
		/// Возвращает коды товара адреса маршрутного листа
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="routeListItemId">Номер адреса МЛ</param>
		/// <returns>Коды товара адреса</returns>
		IList<RouteListItemTrueMarkProductCode> GetRouteListItemProductCodes(IUnitOfWork uow, int routeListItemId);

		/// <summary>
		/// Возвращает коды товара адреса маршрутного листа
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="routeListItemId">Номер адреса МЛ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Коды товара адреса</returns>
		Task<IList<RouteListItemTrueMarkProductCode>> GetRouteListItemProductCodesAsync(
			IUnitOfWork uow,
			int routeListItemId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает коды товара адреса маршрутного листа, отобранные по заданным номерам кодов.
		/// В выборку попадают только коды с заполненным исходным кодом или кодом результата, результат упорядочен по номеру кода.
		/// Пустой список номеров даёт пустой результат без запроса
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="routeListItemId">Номер адреса МЛ</param>
		/// <param name="productCodeIds">Номера кодов товара</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Коды товара адреса, упорядоченные по номеру</returns>
		Task<IList<RouteListItemTrueMarkProductCode>> GetRouteListItemProductCodesByIdsWithSourceOrResultAsync(
			IUnitOfWork uow,
			int routeListItemId,
			IEnumerable<int> productCodeIds,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает исходные коды ЧЗ кодов товара адреса маршрутного листа
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="routeListItemId">Номер адреса МЛ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Исходные коды ЧЗ</returns>
		Task<IList<TrueMarkIdentificationCode>> GetRouteListItemProductCodesSourceCodesAsync(
			IUnitOfWork uow,
			int routeListItemId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Проверяет, есть ли у адреса маршрутного листа коды товара
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="routeListItemId">Номер адреса МЛ</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>true, если у адреса есть хотя бы один код</returns>
		Task<bool> IsRouteListItemHasProductCodesAsync(IUnitOfWork uow, int routeListItemId, CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает коды товара строк талона погрузки
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="carLoadDocumentItemIds">Номера строк талона</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Коды товара строк</returns>
		Task<IList<CarLoadDocumentItemTrueMarkProductCode>> GetCarLoadDocumentItemsProductCodesAsync(
			IUnitOfWork uow,
			IEnumerable<int> carLoadDocumentItemIds,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает число кодов товара по строкам талона погрузки
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="carLoadDocumentItemIds">Номера строк талона</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Словарь: номер строки - число кодов. Строк без кодов в словаре нет</returns>
		Task<IDictionary<int, int>> GetCarLoadDocumentItemsProductCodesCountAsync(
			IUnitOfWork uow,
			IEnumerable<int> carLoadDocumentItemIds,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает исходные коды ЧЗ кодов товара строки талона погрузки
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="carLoadDocumentItemId">Номер строки талона</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Исходные коды ЧЗ</returns>
		Task<IList<TrueMarkIdentificationCode>> GetCarLoadDocumentItemProductCodesSourceCodesAsync(
			IUnitOfWork uow,
			int carLoadDocumentItemId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Проверяет, добавлены ли коды товара (исходный код или код результата) к строкам талона погрузки
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="carLoadDocumentItemIds">Номера строк талона</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>true, если хотя бы у одной строки есть добавленный код</returns>
		Task<bool> IsCarLoadDocumentItemsHaveAddedProductCodesAsync(
			IUnitOfWork uow,
			IEnumerable<int> carLoadDocumentItemIds,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает коды товара строк отпуска самовывоза
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="selfDeliveryDocumentItemIds">Номера строк отпуска самовывоза</param>
		/// <returns>Коды товара строк</returns>
		IList<SelfDeliveryDocumentItemTrueMarkProductCode> GetSelfDeliveryDocumentItemsProductCodes(
			IUnitOfWork uow,
			IEnumerable<int> selfDeliveryDocumentItemIds);

		/// <summary>
		/// Возвращает коды товара строк отпуска самовывоза
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="selfDeliveryDocumentItemIds">Номера строк отпуска самовывоза</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Коды товара строк</returns>
		Task<IList<SelfDeliveryDocumentItemTrueMarkProductCode>> GetSelfDeliveryDocumentItemsProductCodesAsync(
			IUnitOfWork uow,
			IEnumerable<int> selfDeliveryDocumentItemIds,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает число кодов товара по строкам отпуска самовывоза
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="selfDeliveryDocumentItemIds">Номера строк отпуска самовывоза</param>
		/// <returns>Словарь: номер строки - число кодов. Строк без кодов в словаре нет</returns>
		IDictionary<int, int> GetSelfDeliveryDocumentItemsProductCodesCount(
			IUnitOfWork uow,
			IEnumerable<int> selfDeliveryDocumentItemIds);

		/// <summary>
		/// Возвращает число кодов товара по строкам отпуска самовывоза
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="selfDeliveryDocumentItemIds">Номера строк отпуска самовывоза</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Словарь: номер строки - число кодов. Строк без кодов в словаре нет</returns>
		Task<IDictionary<int, int>> GetSelfDeliveryDocumentItemsProductCodesCountAsync(
			IUnitOfWork uow,
			IEnumerable<int> selfDeliveryDocumentItemIds,
			CancellationToken cancellationToken);

		/// <summary>
		/// Возвращает исходные коды ЧЗ кодов товара строки отпуска самовывоза
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="selfDeliveryDocumentItemId">Номер строки отпуска самовывоза</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Исходные коды ЧЗ</returns>
		Task<IList<TrueMarkIdentificationCode>> GetSelfDeliveryDocumentItemProductCodesSourceCodesAsync(
			IUnitOfWork uow,
			int selfDeliveryDocumentItemId,
			CancellationToken cancellationToken);
	}
}
