using System;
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
	/// Репозиторий очереди исходящих документов Диадока
	/// </summary>
	public class DiadocOutgoingContainerRepository : IDiadocOutgoingContainerRepository
	{
		/// <inheritdoc/>
		public async Task<IList<DiadocOutgoingContainer>> GetPendingAsync(
			IUnitOfWork uow,
			int limit,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocOutgoingContainer>()
				.Where(document => (document.Status == DiadocOutgoingContainerStatus.Pending
						|| document.Status == DiadocOutgoingContainerStatus.Error)
					&& document.Attempts < DiadocOutgoingContainer.MaxAttempts
					&& (document.NextAttemptTime == null || document.NextAttemptTime <= DateTime.Now))
				.OrderBy(document => document.Id)
				.Take(limit)
				.ToListAsync(cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<DiadocOutgoingContainer> GetByEdoDocumentIdAsync(
			IUnitOfWork uow,
			int edoDocumentId,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocOutgoingContainer>()
				.FirstOrDefaultAsync(document => document.EdoDocumentId == edoDocumentId, cancellationToken);
		}
	}
}
