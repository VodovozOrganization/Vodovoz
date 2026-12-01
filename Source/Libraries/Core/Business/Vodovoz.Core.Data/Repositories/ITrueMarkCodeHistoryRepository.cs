using QS.DomainModel.UoW;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Репозиторий для получения истории кода маркировки в ДВ
	/// </summary>
	public interface ITrueMarkCodeHistoryRepository
	{
		/// <summary>
		/// Собирает историю по коду маркировки
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="gtin">GTIN кода, может быть не заполнен, если код введён не полностью</param>
		/// <param name="serialNumber">Серийный номер кода</param>
		/// <param name="rawCode">Транспортный код маркировки, используется, если не заполнены GTIN и серийный номер</param>
		/// <returns>Данные истории кода маркировки</returns>
		TrueMarkCodeHistoryData GetCodeHistory(
			IUnitOfWork uow,
			string gtin,
			string serialNumber,
			string rawCode = null);
	}
}
