using System;
using System.Threading;
using System.Threading.Tasks;
using Mindbox.Library.Contracts;

namespace Mindbox.Library.Services
{
	/// <summary>
	/// Создание заказа с бонусами в Mindbox
	/// </summary>
	public interface IMindboxAuthorizedLoyaltyOrderService
	{
		/// <summary>
		/// Создаёт заказ в Mindbox с применёнными бонусами
		/// </summary>
		/// <param name="request">Запрос создания заказа с бонусами</param>
		/// <param name="onlineOrderId">Идентификатор онлайн-заказа ERP</param>
		/// <param name="externalOrderId">Внешний идентификатор онлайн-заказа</param>
		/// <param name="erpCounterpartyId">Идентификатор контрагента ERP</param>
		/// <param name="transactionId">Идентификатор транзакции Mindbox</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результат создания заказа с бонусами</returns>
		Task<MindboxLoyaltyOrderResult> CreateAsync(
			MindboxLoyaltyOrderRequest request,
			int onlineOrderId,
			Guid externalOrderId,
			int erpCounterpartyId,
			Guid transactionId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Отменяет заказ с бонусами в Mindbox
		/// </summary>
		/// <param name="onlineOrderId">Идентификатор онлайн-заказа ERP</param>
		/// <param name="transactionId">Идентификатор транзакции для идемпотентности</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>Результат отмены заказа в Mindbox</returns>
		Task<MindboxOperationResult> CancelAsync(
			int onlineOrderId,
			Guid transactionId,
			CancellationToken cancellationToken);
	}
}
