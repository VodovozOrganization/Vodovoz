using System.Threading.Tasks;
using System.Threading;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;
using System.Collections.Generic;
using QS.DomainModel.UoW;

namespace Vodovoz.Core.Data.Repositories
{
	public interface ITrueMarkCodeRepository
	{
		/// <summary>
		/// Загрузить экземплярные коды маркировки
		/// </summary>
		/// <param name="unitOfWork">IUnitOfWork</param>
		/// <param name="codeIds">Массив идентификаторов кодов маркировки</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Коллекция экземплярных кодов маркировки</returns>
		Task<IEnumerable<TrueMarkIdentificationCode>> LoadIdentificationCodes(
			IUnitOfWork unitOfWork,
			int[] codeIds,
			CancellationToken cancellationToken);

		Task PreloadCodes(IEnumerable<TrueMarkIdentificationCode> codes, CancellationToken cancellationToken);
		Task<TrueMarkTransportCode> FindParentTransportCode(
			TrueMarkIdentificationCode code,
			CancellationToken cancellationToken
		);
		Task<TrueMarkTransportCode> FindParentTransportCode(
			TrueMarkGroupCode code,
			CancellationToken cancellationToken
		);
		Task<TrueMarkGroupCode> GetGroupCode(int id, CancellationToken cancellationToken);

		/// <summary>
		/// Групповые коды, указанные в документах действующих задач ЭДО: чеках, текущих и старых УПД.
		/// Действующая задача - не отменённая и не в процессе отмены. Документы запрашивающей задачи не учитываются
		/// </summary>
		/// <param name="groupCodeIds">Id групповых кодов</param>
		/// <param name="requestingTaskId">Id задачи, которая подбирает коды</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>По одной записи на групповой код с наименьшим id задачи, в документе которой он указан</returns>
		Task<IReadOnlyCollection<GroupCodeInEdoDocumentNode>> GetGroupCodesInActiveEdoDocumentsAsync(
			IEnumerable<int> groupCodeIds,
			int requestingTaskId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Экземплярный код уже используется как итоговый код принятого или заменённого кода товара?
		/// </summary>
		/// <param name="identificationCodeId">Id экземплярного кода</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Признак использования кода</returns>
		Task<bool> IsIdentificationCodeUsedAsResultCodeAsync(int identificationCodeId, CancellationToken cancellationToken);

		/// <summary>
		/// Использования экземплярных кодов как итоговых кодов принятых или заменённых кодов товара, с заказом строки.
		/// Заказ берётся по владельцу строки (строка МЛ, строка талона погрузки, строка самовывоза),
		/// иначе - по заявке ЭДО клиента
		/// </summary>
		/// <param name="identificationCodeIds">Id экземплярных кодов</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>По одной записи на строку кода товара</returns>
		Task<IReadOnlyCollection<TrueMarkResultCodeUsageNode>> GetResultCodeUsagesAsync(
			IEnumerable<int> identificationCodeIds,
			CancellationToken cancellationToken);
	}
}
