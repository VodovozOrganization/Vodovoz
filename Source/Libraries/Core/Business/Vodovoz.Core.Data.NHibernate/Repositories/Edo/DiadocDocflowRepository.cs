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
	/// Репозиторий состояния документооборота Диадока
	/// </summary>
	public class DiadocDocflowRepository : IDiadocDocflowRepository
	{
		/// <inheritdoc/>
		public async Task<DiadocDocflow> GetByDocumentIdAsync(
			IUnitOfWork uow,
			string messageId,
			string entityId,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocDocflow>()
				.FirstOrDefaultAsync(
					docflow => docflow.MessageId == messageId && docflow.EntityId == entityId,
					cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<DiadocDocflow> GetByEdoDocumentIdAsync(
			IUnitOfWork uow,
			int edoDocumentId,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocDocflow>()
				.FirstOrDefaultAsync(docflow => docflow.EdoDocumentId == edoDocumentId, cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<IList<DiadocDocflow>> GetNotCompletedAsync(
			IUnitOfWork uow,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocDocflow>()
				.Where(docflow =>
					docflow.DocFlowState != EdoDocFlowStatus.Succeed
					&& docflow.DocFlowState != EdoDocFlowStatus.Warning
					&& docflow.DocFlowState != EdoDocFlowStatus.Cancelled
					&& docflow.DocFlowState != EdoDocFlowStatus.Error)
				.ToListAsync(cancellationToken);
		}

		/// <inheritdoc/>
		public async Task<DiadocEdoDocflowLastProcessTime> GetLastProcessTimeAsync(
			IUnitOfWork uow,
			string edoAccountId,
			CancellationToken cancellationToken = default)
		{
			return await uow.Session.Query<DiadocEdoDocflowLastProcessTime>()
				.FirstOrDefaultAsync(lastProcessTime => lastProcessTime.EdoAccountId == edoAccountId, cancellationToken);
		}
	}
}
