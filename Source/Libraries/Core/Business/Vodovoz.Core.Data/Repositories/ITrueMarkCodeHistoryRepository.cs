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
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByGtinAndSerialNumber(
			IUnitOfWork uow,
			string gtin,
			string serialNumber);

		/// <summary>
		/// Возвращает экземплярные коды по необработанному коду
		/// </summary>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByRawCode(
			IUnitOfWork uow,
			string rawCode);

		/// <summary>
		/// Возвращает групповые коды по GTIN и серийному номеру
		/// </summary>
		IList<TrueMarkWaterGroupCode> GetGroupCodesByGtinAndSerialNumber(
			IUnitOfWork uow,
			string gtin,
			string serialNumber);

		/// <summary>
		/// Возвращает групповые коды по необработанному коду
		/// </summary>
		IList<TrueMarkWaterGroupCode> GetGroupCodesByRawCode(
			IUnitOfWork uow,
			string rawCode);

		/// <summary>
		/// Возвращает транспортные коды по необработанному коду
		/// </summary>
		IList<TrueMarkTransportCode> GetTransportCodesByRawCode(
			IUnitOfWork uow,
			string rawCode);

		/// <summary>
		/// Возвращает экземплярные коды по родительскому групповому коду
		/// </summary>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByParentGroup(
			IUnitOfWork uow,
			int groupCodeId);

		/// <summary>
		/// Возвращает экземплярные коды по родительскому транспортному коду
		/// </summary>
		IList<TrueMarkWaterIdentificationCode> GetWaterCodesByParentTransport(
			IUnitOfWork uow,
			int transportCodeId);

		/// <summary>
		/// Возвращает дочерние групповые коды по родительскому групповому коду
		/// </summary>
		IList<TrueMarkWaterGroupCode> GetChildGroupCodesByParentGroup(
			IUnitOfWork uow,
			int groupCodeId);

		/// <summary>
		/// Возвращает дочерние групповые коды по родительскому транспортному коду
		/// </summary>
		IList<TrueMarkWaterGroupCode> GetChildGroupCodesByParentTransport(
			IUnitOfWork uow,
			int transportCodeId);

		/// <summary>
		/// Возвращает дочерние транспортные коды
		/// </summary>
		IList<TrueMarkTransportCode> GetChildTransportCodes(
			IUnitOfWork uow,
			int transportCodeId);

		/// <summary>
		/// Возвращает элементы задач ЭДО по идентификаторам кодов товара
		/// </summary>
		IList<EdoTaskItem> GetEdoTaskItemsByProductCodeIds(IUnitOfWork uow, int[] productCodeIds);

		/// <summary>
		/// Возвращает задачи ЭДО по идентификаторам
		/// </summary>
		IList<EdoTask> GetTasksByIds(IUnitOfWork uow, int[] taskIds);

		/// <summary>
		/// Возвращает исходящие документы ЭДО по идентификаторам задач
		/// </summary>
		IList<OrderEdoDocument> GetOutgoingDocumentsByTaskIds(IUnitOfWork uow, int[] taskIds);

		/// <summary>
		/// Возвращает документооборот Такском по идентификаторам документов
		/// </summary>
		IList<TaxcomDocflow> GetTaxcomDocflowsByDocumentIds(IUnitOfWork uow, int[] documentIds);
	}
}
