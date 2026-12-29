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
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Services.Payments.PaymentsByToken;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken
{
	/// <inheritdoc cref="IPaymentByTokenChargeService"/>
	public class PaymentByTokenChargeService : IPaymentByTokenChargeService
	{
		private readonly ILogger<PaymentByTokenChargeService> _logger;
		private readonly ICloudPaymentsApiClient _cloudPaymentsApiClient;
		private readonly ITokenProtector _tokenProtector;
		private readonly IGenericRepository<OnlinePaymentByToken> _paymentByTokenRepository;
		private readonly IOptionsSnapshot<CloudPaymentsOptions> _options;
		private readonly IPaymentByTokenOrganizationResolver _organizationResolver;

		public PaymentByTokenChargeService(
			ILogger<PaymentByTokenChargeService> logger,
			ICloudPaymentsApiClient cloudPaymentsApiClient,
			ITokenProtector tokenProtector,
			IGenericRepository<OnlinePaymentByToken> paymentByTokenRepository,
			IOptionsSnapshot<CloudPaymentsOptions> options,
			IPaymentByTokenOrganizationResolver organizationResolver)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_cloudPaymentsApiClient = cloudPaymentsApiClient ?? throw new ArgumentNullException(nameof(cloudPaymentsApiClient));
			_tokenProtector = tokenProtector ?? throw new ArgumentNullException(nameof(tokenProtector));
			_paymentByTokenRepository = paymentByTokenRepository ?? throw new ArgumentNullException(nameof(paymentByTokenRepository));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_organizationResolver = organizationResolver ?? throw new ArgumentNullException(nameof(organizationResolver));
		}

		/// <inheritdoc />
		public async Task<PaymentByTokenChargeResult> TryChargeAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			int attemptNumber,
			CancellationToken cancellationToken)
		{
			// X-Request-ID идемпотентен для попытки: один и тот же номер попытки всегда даёт один и тот же ключ (ТЗ 5904, п.3.3).
			// Ретраи при технической ошибке выполняются с тем же requestId - дубль отклонится на стороне CloudPayments.
			var requestId = $"autoorder-{onlineOrder.Id}-{attemptNumber}";
			var paymentByTokenOptions = _options.Value.PaymentByToken;
			
			PaymentByTokenChargeResult result = null;

			for(var retry = 0; retry <= paymentByTokenOptions.TechnicalErrorRetryCount; retry++)
			{
				if(retry > 0)
				{
					await Task.Delay(paymentByTokenOptions.TechnicalErrorRetryDelaySeconds, cancellationToken);
				}

				_logger.LogWarning(
					"Повтор {Retry} из {MaxRetries} списания для заказа {OnlineOrderId}, requestId {RequestId}",
					retry,
					paymentByTokenOptions.TechnicalErrorRetryCount,
					onlineOrder.Id,
					requestId);
				
				result = await TryChargeOnceAsync(uow, onlineOrder, requestId, cancellationToken);

				if(result.Outcome != PaymentByTokenChargeOutcome.TechnicalError)
				{
					return result;
				}
			}

			_logger.LogError(
				"Списание для заказа {OnlineOrderId} не удалось после {MaxRetries} повторов, requestId {RequestId}: {Message}",
				onlineOrder.Id,
				paymentByTokenOptions.TechnicalErrorRetryCount,
				requestId,
				result?.Message);

			return result;
		}

		private async Task<PaymentByTokenChargeResult> TryChargeOnceAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			string requestId,
			CancellationToken cancellationToken)
		{
			try
			{
				var paymentByTokenOptions = _options.Value.PaymentByToken;
				
				if(!paymentByTokenOptions.Enabled)
				{
					return PaymentByTokenChargeResult.TechnicalError("Списания по токену отключены конфигурацией");
				}

				var template = onlineOrder.Template;
				if(template is null)
				{
					// списание предусмотрено только для заказов, созданных из шаблона
					return PaymentByTokenChargeResult.TechnicalError($"У онлайн заказа {onlineOrder.Id} нет шаблона автозаказа");
				}

				var paymentByToken = await GetPaymentByTokenAsync(uow, template.Id, cancellationToken);
				
				if(paymentByToken is null
					|| string.IsNullOrWhiteSpace(paymentByToken.Token))
				{
					return PaymentByTokenChargeResult.TechnicalError(
						$"Для шаблона {template.Id} не найден платёж по токену");
				}

				var token = _tokenProtector.Unprotect(paymentByToken.Token);
				
				if(string.IsNullOrWhiteSpace(token))
				{
					return PaymentByTokenChargeResult.TechnicalError(
						$"Не удалось расшифровать сохранённый токен шаблона {template.Id}");
				}

				var amount = onlineOrder.OnlineOrderSum;
				if(amount <= 0)
				{
					return PaymentByTokenChargeResult.TechnicalError(
						$"Сумма заказа {onlineOrder.Id} не может быть меньше либо равной нуля: {amount}");
				}

				var organization = _organizationResolver.GetOrganizationForOnlineOrder(uow, onlineOrder);

				if(organization is null)
				{
					return PaymentByTokenChargeResult.TechnicalError(
						$"Не удалось определить организацию для онлайн заказа {onlineOrder.Id}");
				}

				// организацию могли изменить - перед каждым списанием фиксируем актуальную в токене
				if(paymentByToken.OrganizationId != organization.Id)
				{
					paymentByToken.OrganizationId = organization.Id;
					await uow.SaveAsync(paymentByToken, cancellationToken: cancellationToken);

					_logger.LogInformation(
						"Организация в токене шаблона {TemplateId} обновлена на {OrganizationId} перед списанием заказа {OnlineOrderId}",
						template.Id,
						organization.Id,
						onlineOrder.Id);
				}

				var publicId = organization.CloudPaymentsPublicId;

				if(string.IsNullOrWhiteSpace(publicId))
				{
					// без PublicId организации списать не получится
					return PaymentByTokenChargeResult.TechnicalError(
						$"У организации {organization.Id} \"{organization.Name}\" не задан PublicId CloudPayments");
				}

				var request = new CloudPaymentsTokenChargeRequest(
					amount,
					paymentByTokenOptions.Currency,
					paymentByToken.AccountId,
					token,
					onlineOrder.Id,
					$"Оплата по автозаказу {onlineOrder.Id}");

				var response = await _cloudPaymentsApiClient.ChargeByTokenAsync(request, requestId, publicId, cancellationToken);

				if(!response.Success || response.Model is null)
				{
					// защита от двойного списания: проверяем, не прошёл ли платёж фактически
					await CheckPossibleDoubleChargeAsync(onlineOrder.Id, paymentByToken.AccountId, requestId, publicId, cancellationToken);

					return PaymentByTokenChargeResult.TechnicalError(
						$"CloudPayments вернул ошибку: {response.Message} ({response.ErrorCode})", organization.Id);
				}

				var model = response.Model;

				if(model.Status == CloudPaymentsTransactionStatus.Completed)
				{
					_logger.LogInformation(
						"Списание по токену успешно: заказ {OnlineOrderId}, транзакция {TransactionId}, сумма {Amount}",
						onlineOrder.Id,
						model.TransactionId,
						model.Amount);

					return PaymentByTokenChargeResult.Charged(model.TransactionId, organization.Id, model.Amount, model.CreatedDateIso);
				}

				if(model.Status == CloudPaymentsTransactionStatus.Declined
					|| model.Status == CloudPaymentsTransactionStatus.Cancelled)
				{
					return PaymentByTokenChargeResult.Declined(
						organization.Id,
						model.ReasonCode,
						$"Списание отклонено: статус {model.Status}, код {model.StatusCode}");
				}

				if(model.Status == CloudPaymentsTransactionStatus.AwaitingAuthentication
					|| !string.IsNullOrWhiteSpace(model.AcsUrl))
				{
					return PaymentByTokenChargeResult.ThreeDsRequired(organization.Id, model.AcsUrl);
				}

				// Created/Pending/Authorized - статус не определён, проверяем фактическое состояние платежа
				await CheckPossibleDoubleChargeAsync(onlineOrder.Id, paymentByToken.AccountId, requestId, publicId, cancellationToken);

				return PaymentByTokenChargeResult.TechnicalError(
					$"Неопределённый статус списания: {model.Status} ({model.StatusCode})");
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка списания по токену для заказа {OnlineOrderId}", onlineOrder.Id);
				return PaymentByTokenChargeResult.TechnicalError(ex.Message);
			}
		}

		private async Task<OnlinePaymentByToken> GetPaymentByTokenAsync(
			IUnitOfWork uow,
			int templateId,
			CancellationToken cancellationToken)
		{
			var payments = await _paymentByTokenRepository.GetAsync(
				uow,
				x => x.OnlineOrderTemplateId == templateId,
				cancellationToken: cancellationToken);

			return payments.Value.FirstOrDefault();
		}

		private async Task CheckPossibleDoubleChargeAsync(
			int onlineOrderId,
			string accountId,
			string requestId,
			string publicId,
			CancellationToken cancellationToken)
		{
			try
			{
				var findRequest = new CloudPaymentsFindPaymentRequest
				{
					InvoiceId = onlineOrderId,
					AccountId = accountId
				};

				var findResponse = await _cloudPaymentsApiClient.FindPaymentAsync(findRequest, requestId, publicId, cancellationToken);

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
