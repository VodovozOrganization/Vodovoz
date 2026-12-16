using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CloudPaymentsApi.Client;
using CloudPaymentsApi.Library.Configs;
using CloudPaymentsApi.Library.Models;
using CloudPaymentsApi.Library.Requests;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Services.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments
{
	/// <inheritdoc cref="IRecurrentPaymentChargeService"/>
	public class RecurrentPaymentChargeService : IRecurrentPaymentChargeService
	{
		private readonly ILogger<RecurrentPaymentChargeService> _logger;
		private readonly ICloudPaymentsApiClient _cloudPaymentsApiClient;
		private readonly ITokenProtector _tokenProtector;
		private readonly IGenericRepository<OnlineRecurrentPayment> _recurrentPaymentRepository;
		private readonly IOptionsSnapshot<CloudPaymentsOptions> _options;

		public RecurrentPaymentChargeService(
			ILogger<RecurrentPaymentChargeService> logger,
			ICloudPaymentsApiClient cloudPaymentsApiClient,
			ITokenProtector tokenProtector,
			IGenericRepository<OnlineRecurrentPayment> recurrentPaymentRepository,
			IOptionsSnapshot<CloudPaymentsOptions> options)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_cloudPaymentsApiClient = cloudPaymentsApiClient ?? throw new ArgumentNullException(nameof(cloudPaymentsApiClient));
			_tokenProtector = tokenProtector ?? throw new ArgumentNullException(nameof(tokenProtector));
			_recurrentPaymentRepository = recurrentPaymentRepository ?? throw new ArgumentNullException(nameof(recurrentPaymentRepository));
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc />
		public async Task<RecurrentPaymentChargeResult> TryChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int attemptNumber,
			CancellationToken cancellationToken)
		{
			// X-Request-ID идемпотентен для попытки: один и тот же номер попытки всегда даёт один и тот же ключ (ТЗ 5904, п.3.3).
			// Ретраи при технической ошибке выполняются с тем же requestId - дубль отклонится на стороне CloudPayments.
			var requestId = $"autoorder-{onlineOrder.Id}-{attemptNumber}";
			var recurrentPaymentsOptions = _options.Value.RecurrentPaymentsOptions;
			
			RecurrentPaymentChargeResult result = null;

			for(var retry = 0; retry <= recurrentPaymentsOptions.TechnicalErrorRetryCount; retry++)
			{
				if(retry > 0)
				{
					await Task.Delay(recurrentPaymentsOptions.TechnicalErrorRetryDelaySeconds, cancellationToken);
				}

				_logger.LogWarning(
					"Повтор {Retry} из {MaxRetries} списания для заказа {OnlineOrderId}, requestId {RequestId}",
					retry,
					recurrentPaymentsOptions.TechnicalErrorRetryCount,
					onlineOrder.Id,
					requestId);
				
				result = await TryChargeOnceAsync(uow, onlineOrder, requestId, cancellationToken);

				if(result.Outcome != RecurrentPaymentChargeOutcome.TechnicalError)
				{
					return result;
				}
			}

			_logger.LogError(
				"Списание для заказа {OnlineOrderId} не удалось после {MaxRetries} повторов, requestId {RequestId}: {Message}",
				onlineOrder.Id,
				recurrentPaymentsOptions.TechnicalErrorRetryCount,
				requestId,
				result?.Message);

			return result;
		}

		private async Task<RecurrentPaymentChargeResult> TryChargeOnceAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			string requestId,
			CancellationToken cancellationToken)
		{
			try
			{
				var recurrentPaymentsOptions = _options.Value.RecurrentPaymentsOptions;
				
				if(!recurrentPaymentsOptions.Enabled)
				{
					return RecurrentPaymentChargeResult.TechnicalError("Рекуррентные списания отключены конфигурацией");
				}

				var template = onlineOrder.Template;
				if(template is null)
				{
					// списание предусмотрено только для заказов, созданных из шаблона
					return RecurrentPaymentChargeResult.TechnicalError($"У онлайн заказа {onlineOrder.Id} нет шаблона автозаказа");
				}

				var recurrentPayment = await GetRecurrentPaymentAsync(uow, template.Id, cancellationToken);
				
				if(recurrentPayment is null
					|| string.IsNullOrWhiteSpace(recurrentPayment.Token))
				{
					return RecurrentPaymentChargeResult.TechnicalError(
						$"Для шаблона {template.Id} не найден рекуррентный платёж с токеном");
				}

				var token = _tokenProtector.Unprotect(recurrentPayment.Token);
				if(string.IsNullOrWhiteSpace(token))
				{
					return RecurrentPaymentChargeResult.TechnicalError(
						$"Не удалось расшифровать токен рекуррентного платежа шаблона {template.Id}");
				}

				var amount = onlineOrder.OnlineOrderSum;
				if(amount <= 0)
				{
					return RecurrentPaymentChargeResult.TechnicalError(
						$"Сумма заказа {onlineOrder.Id} не может быть меньше либо равной нуля: {amount}");
				}

				// TODO-6115 уточнить, что класть в InvoiceId (открытый вопрос №12)
				var request = new CloudPaymentsTokenChargeRequest(
					amount,
					recurrentPaymentsOptions.Currency,
					recurrentPayment.AccountId,
					token,
					onlineOrder.Id,
					recurrentPaymentsOptions.DefaultDescription);

				var response = await _cloudPaymentsApiClient.ChargeByTokenAsync(request, requestId, cancellationToken);

				if(!response.Success || response.Model is null)
				{
					// защита от двойного списания: проверяем, не прошёл ли платёж фактически
					await CheckPossibleDoubleChargeAsync(onlineOrder.Id, recurrentPayment.AccountId, requestId, cancellationToken);

					return RecurrentPaymentChargeResult.TechnicalError(
						$"CloudPayments вернул ошибку: {response.Message} ({response.ErrorCode})");
				}

				var model = response.Model;

				if(model.Status == CloudPaymentsTransactionStatus.Completed)
				{
					_logger.LogInformation(
						"Рекуррентное списание успешно: заказ {OnlineOrderId}, транзакция {TransactionId}, сумма {Amount}",
						onlineOrder.Id,
						model.TransactionId,
						model.Amount);

					return RecurrentPaymentChargeResult.Charged(model.TransactionId, model.Amount);
				}

				if(model.Status == CloudPaymentsTransactionStatus.Declined
					|| model.Status == CloudPaymentsTransactionStatus.Cancelled)
				{
					return RecurrentPaymentChargeResult.Declined(
						model.ReasonCode,
						$"Списание отклонено: статус {model.Status}, код {model.StatusCode}");
				}

				if(model.Status == CloudPaymentsTransactionStatus.AwaitingAuthentication
					|| !string.IsNullOrWhiteSpace(model.AcsUrl))
				{
					return RecurrentPaymentChargeResult.ThreeDsRequired(model.AcsUrl);
				}

				// Created/Pending/Authorized - статус не определён, проверяем фактическое состояние платежа
				await CheckPossibleDoubleChargeAsync(onlineOrder.Id, recurrentPayment.AccountId, requestId, cancellationToken);

				return RecurrentPaymentChargeResult.TechnicalError(
					$"Неопределённый статус списания: {model.Status} ({model.StatusCode})");
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка рекуррентного списания для заказа {OnlineOrderId}", onlineOrder.Id);
				return RecurrentPaymentChargeResult.TechnicalError(ex.Message);
			}
		}

		private async Task<OnlineRecurrentPayment> GetRecurrentPaymentAsync(
			IUnitOfWork uow,
			int templateId,
			CancellationToken cancellationToken)
		{
			var payments = await _recurrentPaymentRepository.GetAsync(
				uow,
				x => x.OnlineOrderTemplateId == templateId,
				cancellationToken: cancellationToken);

			return payments.Value.FirstOrDefault();
		}

		private async Task CheckPossibleDoubleChargeAsync(
			int onlineOrderId,
			string accountId,
			string requestId,
			CancellationToken cancellationToken)
		{
			try
			{
				var findRequest = new CloudPaymentsFindPaymentRequest
				{
					InvoiceId = onlineOrderId,
					AccountId = accountId
				};

				var findResponse = await _cloudPaymentsApiClient.FindPaymentAsync(findRequest, requestId, cancellationToken);

				if(findResponse.Success && findResponse.Model != null)
				{
					_logger.LogWarning(
						"Возможное двойное списание: заказ {OnlineOrderId}, найден платёж {TransactionId} со статусом {Status}",
						onlineOrderId,
						findResponse.Model.TransactionId,
						findResponse.Model.Status);
				}

				// TODO-6115 открытый вопрос №2: надёжность поиска по InvoiceId при нескольких попытках одного заказа
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Не удалось проверить платёж CloudPayments для заказа {OnlineOrderId}", onlineOrderId);
			}
		}
	}
}
