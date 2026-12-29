using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.Repositories
{
	/// <summary>
	/// Репозиторий состояния документооборота Диадока
	/// </summary>
	public interface IDiadocDocflowRepository
	{
		/// <summary>
		/// Возвращает документооборот по идентификаторам документа в Диадоке
		/// </summary>
		Task<DiadocDocflow> GetByDocumentIdAsync(
			IUnitOfWork uow,
			string messageId,
			string entityId,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Возвращает документооборот по идентификатору документа ЭДО на нашей стороне
		/// </summary>
		Task<DiadocDocflow> GetByEdoDocumentIdAsync(
			IUnitOfWork uow,
			int edoDocumentId,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Возвращает незавершённые документообороты
		/// </summary>
		Task<IList<DiadocDocflow>> GetNotCompletedAsync(
			IUnitOfWork uow,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Возвращает отметки времени последних обработанных событий для ЭДО-аккаунта
		/// </summary>
		Task<DiadocEdoDocflowLastProcessTime> GetLastProcessTimeAsync(
			IUnitOfWork uow,
			string edoAccountId,
			CancellationToken cancellationToken = default);
	}
}
