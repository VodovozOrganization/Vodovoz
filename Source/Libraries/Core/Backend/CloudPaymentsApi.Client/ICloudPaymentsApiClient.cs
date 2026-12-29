using CloudPaymentsApi.Library.Models;
using CloudPaymentsApi.Library.Requests;
using CloudPaymentsApi.Library.Responses;
using System.Threading;
using System.Threading.Tasks;

namespace CloudPaymentsApi.Client
{
	/// <summary>
	/// Клиент для взаимодействия с API CloudPayments
	/// </summary>
	public interface ICloudPaymentsApiClient
	{
		/// <summary>
		/// Получает информацию о транзакции по её идентификатору
		/// </summary>
		/// <param name="transactionId">Идентификатор транзакции в системе CloudPayments</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>
		/// Объект ответа <see cref="CloudPaymentsResponse{T}"/> с данными о транзакции <see cref="CloudPaymentsTransaction"/>
		/// </returns>
		Task<CloudPaymentsResponse<CloudPaymentsTransaction>> GetTransactionAsync(long transactionId, CancellationToken cancellationToken);

		/// <summary>
		/// Выполняет возврат средств по транзакции
		/// </summary>
		/// <param name="request">Параметры запроса на возврат средств <see cref="CloudPaymentsRefundRequest"/></param>
		/// <param name="idempotenceKey">Ключ идемпотентности</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>
		/// Объект ответа <see cref="CloudPaymentsResponse{T}"/> с результатом возврата <see cref="CloudPaymentsRefundResult"/>
		/// </returns>
		Task<CloudPaymentsResponse<CloudPaymentsRefundResult>> RefundAsync(CloudPaymentsRefundRequest request, string idempotenceKey, CancellationToken cancellationToken);

		/// <summary>
		/// Выполняет списание средств по сохранённому токену карты
		/// </summary>
		/// <param name="request">Параметры запроса на списание по токену <see cref="CloudPaymentsTokenChargeRequest"/></param>
		/// <param name="requestId">Идентификатор запроса для идемпотентности (X-Request-ID)</param>
		/// <param name="publicId">Идентификатор организации в CP</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>
		/// Объект ответа <see cref="CloudPaymentsResponse{T}"/> с результатом списания <see cref="CloudPaymentsTokenChargeResult"/>
		/// </returns>
		Task<CloudPaymentsResponse<CloudPaymentsTokenChargeResult>> ChargeByTokenAsync(
			CloudPaymentsTokenChargeRequest request,
			string requestId,
			string publicId,
			CancellationToken cancellationToken);

		/// <summary>
		/// Выполняет поиск платежа в системе CloudPayments
		/// </summary>
		/// <param name="request">Параметры поиска платежа <see cref="CloudPaymentsFindPaymentRequest"/></param>
		/// <param name="requestId">Идентификатор запроса для идемпотентности (X-Request-ID)</param>
		/// <param name="publicId">Идентификатор организации в CP</param>
		/// <param name="cancellationToken">Токен отмены</param>
		/// <returns>
		/// Объект ответа <see cref="CloudPaymentsResponse{T}"/> с найденной транзакцией <see cref="CloudPaymentsTransaction"/>
		/// </returns>
		Task<CloudPaymentsResponse<CloudPaymentsTransaction>> FindPaymentAsync(
			CloudPaymentsFindPaymentRequest request,
			string requestId,
			string publicId,
			CancellationToken cancellationToken);
	}
}
