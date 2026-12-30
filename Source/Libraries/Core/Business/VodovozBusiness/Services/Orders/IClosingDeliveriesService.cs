using QS.DomainModel.UoW;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VodovozBusiness.EntityRepositories.Nodes;

namespace VodovozBusiness.Services.Orders
{
	/// <summary>
	/// Сервис для закрытия поставок у контрагентов с просроченной задолженностью и открытия поставок у контрагентов с отсутствующей просроченной задолженностью
	/// </summary>
	public interface IClosingDeliveriesService
	{
		/// <summary>
		/// Закрытие поставок у контрагентов с просроченной задолженностью
		/// </summary>
		/// <param name="unitOfWork">Unit of Work</param>
		/// <param name="counterpartyId">Id контрагента, null - все контрагенты</param>
		/// <param name="isAquaLineIncluded">Учитывать ли долг перед организацией Аква Лайн</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Просроченные долги контрагентов по организациям, пустая коллекция - поставки никому не закрыты</returns>
		Task<IReadOnlyCollection<OverdueDebtOverPeriodLimitAggregateNode>> CloseDeliveriesForDebtorsAsync(
			IUnitOfWork unitOfWork,
			int? counterpartyId = null,
			bool isAquaLineIncluded = false,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Открытие поставок у контрагента с отсутствующей просроченной задолженностью
		/// </summary>
		/// <param name="unitOfWork">Unit of Work</param>
		/// <param name="counterpartyId">Id контрагента</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Задача проверки долга и открытия поставок</returns>
		Task CheckAndOpenDeliveriesAsync(IUnitOfWork unitOfWork, int counterpartyId, CancellationToken cancellationToken = default);
	}
}
