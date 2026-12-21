using System.Threading;
using System.Threading.Tasks;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Edo;

namespace EdoService.Library.Services
{
	/// <summary>
	/// Сохраняет заявку счета и запускает создание неформализованной задачи ЭДО
	/// </summary>
	public interface IBillEdoRequestSender
	{
		/// <summary>
		/// Сохраняет заявку счета и событие её создания в одной транзакции
		/// </summary>
		/// <param name="request">Заявка счета без созданной задачи</param>
		/// <param name="source">Источник запуска отправки</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Идентификатор сохраненной заявки</returns>
		Task<int> SendAsync(
			InformalEdoRequest request, EdoRequestSource source, CancellationToken cancellationToken = default);

		/// <summary>
		/// Сохраняет заявку, событие её создания и изменения инициатора в одной транзакции
		/// </summary>
		/// <param name="uow">Единица работы инициатора отправки</param>
		/// <param name="request">Заявка счета без созданной задачи</param>
		/// <param name="source">Источник запуска отправки</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Идентификатор сохраненной заявки</returns>
		Task<int> SendAsync(
			IUnitOfWork uow, InformalEdoRequest request, EdoRequestSource source, CancellationToken cancellationToken = default);
	}
}
