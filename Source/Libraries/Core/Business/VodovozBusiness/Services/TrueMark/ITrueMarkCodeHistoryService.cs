using QS.DomainModel.UoW;
using Vodovoz.Core.Data.Repositories;

namespace VodovozBusiness.Services.TrueMark
{
	/// <summary>
	/// Сервис получения истории кода маркировки в ДВ
	/// </summary>
	public interface ITrueMarkCodeHistoryService
	{
		/// <summary>
		/// Собирает историю по коду маркировки
		/// </summary>
		/// <param name="uow">UnitOfWork</param>
		/// <param name="gtin">GTIN кода</param>
		/// <param name="serialNumber">Серийный номер кода</param>
		/// <param name="rawCode">Транспортный код маркировки</param>
		/// <returns>Данные истории кода маркировки</returns>
		TrueMarkCodeHistoryData GetCodeHistory(
			IUnitOfWork uow,
			string gtin,
			string serialNumber,
			string rawCode = null);
	}
}
