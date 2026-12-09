using BitrixNotificationsSend.Contracts;
using BitrixNotificationsSend.Contracts.Dto;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Results;

namespace BitrixNotificationsSend.Client
{
	/// <summary>
	/// Клиент создания сделок по документам перемещения в Битрикс24 пакетными запросами batch.json
	/// </summary>
	public interface IMovementDocumentBitrixDealsClient
	{
		/// <summary>
		/// Пакетное создание сделок смарт-процесса в Битрикс24 по документам перемещения
		/// </summary>
		/// <param name="movementDocumentDeals">
		/// Данные по документам перемещения,
		/// не более <see cref="BitrixApiLimits.MaxBatchCommandsCount"/> за один вызов
		/// </param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>
		/// Результат отправки с ключами команд созданных сделок, идентификаторами созданных сделок,
		/// ошибками по отдельным сделкам и данными об операционном бюджете Битрикс24
		/// </returns>
		Task<Result<BitrixBatchResult>> SendMovementDocumentDeals(
			IEnumerable<MovementDocumentDealDto> movementDocumentDeals,
			CancellationToken cancellationToken);
	}
}
