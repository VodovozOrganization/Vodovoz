using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Репозиторий очереди исходящих документов Диадока
	/// </summary>
	public interface IDiadocOutgoingContainerRepository
	{
		/// <summary>
		/// Возвращает документы, ожидающие отправки
		/// </summary>
		Task<IList<DiadocOutgoingContainer>> GetPendingAsync(
			IUnitOfWork uow,
			int limit,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Возвращает документ по идентификатору исходящего документа ЭДО
		/// </summary>
		Task<DiadocOutgoingContainer> GetByEdoDocumentIdAsync(
			IUnitOfWork uow,
			int edoDocumentId,
			CancellationToken cancellationToken = default);
	}
}
