using QS.DomainModel.UoW;
using System.Collections.Generic;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Репозиторий исходных данных для истории кода маркировки
	/// </summary>
	public interface ITrueMarkCodeHistoryRepository
	{
		/// <summary>
		/// Возвращает экземплярные коды по GTIN и серийному номеру
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="gtin">GTIN кода</param>
		/// <param name="serialNumber">Серийный номер кода</param>
		/// <returns>Список найденных экземплярных кодов</returns>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByGtinAndSerialNumber(
			IUnitOfWork uow,
			string gtin,
			string serialNumber);

		/// <summary>
		/// Возвращает экземплярные коды по необработанному коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="rawCode">Необработанный код маркировки</param>
		/// <returns>Список найденных экземплярных кодов</returns>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByRawCode(
			IUnitOfWork uow,
			string rawCode);

		/// <summary>
		/// Возвращает групповые коды по GTIN и серийному номеру
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="gtin">GTIN группового кода</param>
		/// <param name="serialNumber">Серийный номер группового кода</param>
		/// <returns>Список найденных групповых кодов</returns>
		IList<TrueMarkWaterGroupCode> GetGroupCodesByGtinAndSerialNumber(
			IUnitOfWork uow,
			string gtin,
			string serialNumber);

		/// <summary>
		/// Возвращает групповые коды по необработанному коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="rawCode">Необработанный код маркировки</param>
		/// <returns>Список найденных групповых кодов</returns>
		IList<TrueMarkWaterGroupCode> GetGroupCodesByRawCode(
			IUnitOfWork uow,
			string rawCode);

		/// <summary>
		/// Возвращает транспортные коды по необработанному коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="rawCode">Необработанный код маркировки</param>
		/// <returns>Список найденных транспортных кодов</returns>
		IList<TrueMarkTransportCode> GetTransportCodesByRawCode(
			IUnitOfWork uow,
			string rawCode);

		/// <summary>
		/// Возвращает экземплярные коды по родительскому групповому коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="groupCodeId">Идентификатор родительского группового кода</param>
		/// <returns>Список экземплярных кодов</returns>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByParentGroup(
			IUnitOfWork uow,
			int groupCodeId);

		/// <summary>
		/// Возвращает экземплярные коды по родительскому транспортному коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="transportCodeId">Идентификатор родительского транспортного кода</param>
		/// <returns>Список экземплярных кодов</returns>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByParentTransport(
			IUnitOfWork uow,
			int transportCodeId);

		/// <summary>
		/// Возвращает дочерние групповые коды по родительскому групповому коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="groupCodeId">Идентификатор родительского группового кода</param>
		/// <returns>Список дочерних групповых кодов</returns>
		IList<TrueMarkWaterGroupCode> GetChildGroupCodesByParentGroup(
			IUnitOfWork uow,
			int groupCodeId);

		/// <summary>
		/// Возвращает дочерние групповые коды по родительскому транспортному коду
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="transportCodeId">Идентификатор родительского транспортного кода</param>
		/// <returns>Список дочерних групповых кодов</returns>
		IList<TrueMarkWaterGroupCode> GetChildGroupCodesByParentTransport(
			IUnitOfWork uow,
			int transportCodeId);

		/// <summary>
		/// Возвращает дочерние транспортные коды
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="transportCodeId">Идентификатор родительского транспортного кода</param>
		/// <returns>Список дочерних транспортных кодов</returns>
		IList<TrueMarkTransportCode> GetChildTransportCodes(
			IUnitOfWork uow,
			int transportCodeId);

		/// <summary>
		/// Возвращает элементы задач ЭДО по идентификаторам кодов товара
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="productCodeIds">Идентификаторы кодов товара</param>
		/// <returns>Список элементов задач ЭДО</returns>
		IList<EdoTaskItem> GetEdoTaskItemsByProductCodeIds(IUnitOfWork uow, int[] productCodeIds);

		/// <summary>
		/// Возвращает задачи ЭДО по идентификаторам
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="taskIds">Идентификаторы задач ЭДО</param>
		/// <returns>Список задач ЭДО</returns>
		IList<EdoTask> GetTasksByIds(IUnitOfWork uow, int[] taskIds);

		/// <summary>
		/// Возвращает исходящие документы ЭДО по идентификаторам задач
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="taskIds">Идентификаторы задач ЭДО</param>
		/// <returns>Список исходящих документов ЭДО</returns>
		IList<OrderEdoDocument> GetOutgoingDocumentsByTaskIds(IUnitOfWork uow, int[] taskIds);

		/// <summary>
		/// Возвращает документооборот Такском по идентификаторам документов
		/// </summary>
		/// <param name="uow">Единица работы</param>
		/// <param name="documentIds">Идентификаторы документов ЭДО</param>
		/// <returns>Список документооборотов Такском</returns>
		IList<TaxcomDocflow> GetTaxcomDocflowsByDocumentIds(IUnitOfWork uow, int[] documentIds);
	}
}
