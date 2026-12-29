using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.NHibernate.Repositories.Edo
{
	/// <summary>
	/// Репозиторий состояния отношений с контрагентами в Диадоке
	/// </summary>
	public class DiadocCounteragentRepository : IDiadocCounteragentRepository
	{
		/// <inheritdoc/>
		public async Task<DiadocCounteragent> GetByBoxIdAsync(
			IUnitOfWork uow,
			string counteragentBoxId,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocCounteragent>()
				.FirstOrDefaultAsync(counteragent => counteragent.CounteragentBoxId == counteragentBoxId, cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<IList<DiadocCounteragent>> GetNotInvitedAsync(
			IUnitOfWork uow,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocCounteragent>()
				.Where(counteragent => counteragent.InvitationSentTime == null)
				.ToListAsync(cancellationToken);
		}
	}
}
