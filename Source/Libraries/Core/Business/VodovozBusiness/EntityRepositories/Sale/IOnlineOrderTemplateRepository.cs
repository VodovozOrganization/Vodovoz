using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using VodovozBusiness.Nodes;

namespace VodovozBusiness.EntityRepositories.Sale
{
	public interface IOnlineOrderTemplateRepository
	{
		/// <summary>
		/// Получение количества "рабочих" шаблонов клиента(всех, которые не архивные, дабы исключить перебор по максимуму)
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="counterpartyId">Идентификатор клиента</param>
		/// <returns></returns>
		int GetActiveOnlineOrderTemplatesCount(IUnitOfWork uow, int counterpartyId);

		/// <summary>
		/// Существует такой не архивный шаблон
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="templateId">Идентификатор шаблона</param>
		/// <returns></returns>
		bool NotArchiveTemplateExists(IUnitOfWork uow, int templateId);

		/// <summary>
		/// Шаблон принадлежит клиенту
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="templateId">Идентификатор шаблона</param>
		/// <param name="counterpartyId">Идентификатор клиента</param>
		/// <returns></returns>
		bool OnlineOrderTemplateFromCounterparty(IUnitOfWork uow, int templateId, int? counterpartyId);

		Task<IEnumerable<int>> GetActiveOnlineOrdersTemplatesForCreateOrdersAsync(
			IUnitOfWork uow,
			DateTime dateTime,
			CancellationToken cancellationToken);
		
		/// <summary>
		/// Получение данных шаблонов автозаказов
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="templatesIds">Список идентификаторов шаблонов</param>
		/// <returns></returns>
		Task<OnlineOrdersTemplatesData> GetOnlineOrdersTemplatesDataAsync(
			IUnitOfWork uow,
			IEnumerable<int> templatesIds);

		/// <summary>
		/// Получение данных сохраненного шаблона автозаказа
		/// </summary>
		/// <param name="uow">unit of work</param>
		/// <param name="templateId">Идентификатор шаблона</param>
		/// <returns></returns>
		Task<SavedOnlineOrderTemplateData> GetSavedOnlineOrderTemplateDataAsync(IUnitOfWork uow, int templateId);
	}
}
