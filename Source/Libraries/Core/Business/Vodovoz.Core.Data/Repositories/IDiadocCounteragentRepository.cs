using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Репозиторий состояния отношений с контрагентами в Диадоке
	/// </summary>
	public interface IDiadocCounteragentRepository
	{
		/// <summary>
		/// Возвращает контрагента по идентификатору его ящика
		/// </summary>
		Task<DiadocCounteragent> GetByBoxIdAsync(
			IUnitOfWork uow,
			string counteragentBoxId,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Возвращает контрагентов, которым ещё не отправлено приглашение
		/// </summary>
		Task<IList<DiadocCounteragent>> GetNotInvitedAsync(
			IUnitOfWork uow,
			CancellationToken cancellationToken = default);
	}
}
