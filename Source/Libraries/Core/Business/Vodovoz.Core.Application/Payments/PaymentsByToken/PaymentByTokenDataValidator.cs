using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Errors.Orders;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken
{
	/// <inheritdoc cref="IPaymentByTokenDataValidator"/>
	public class PaymentByTokenDataValidator : IPaymentByTokenDataValidator
	{
		private readonly ILogger<PaymentByTokenDataValidator> _logger;

		public PaymentByTokenDataValidator(ILogger<PaymentByTokenDataValidator> logger)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <inheritdoc />
		public Result ValidateFormat(TemplatePaymentByTokenData recurrentPaymentData)
		{
			if(recurrentPaymentData is null)
			{
				_logger.LogWarning("Данные рекуррентного платежа не переданы при привязке к шаблону {TemplateId}",
					null);
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyPaymentByToken);
			}

			if(string.IsNullOrWhiteSpace(recurrentPaymentData.Token))
			{
				_logger.LogWarning("Пустой токен рекуррентного платежа при привязке");
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyToken);
			}

			if(string.IsNullOrWhiteSpace(recurrentPaymentData.AccountId))
			{
				_logger.LogWarning("Пустой accountId рекуррентного платежа при привязке");
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyAccountId);
			}

			return Result.Success();
		}

		/// <inheritdoc />
		public Task<Result> ValidateCounterpartyAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			TemplatePaymentByTokenData recurrentPaymentData,
			CancellationToken cancellationToken)
		{
			if(template.ExternalCounterpartyId is null)
			{
				_logger.LogWarning("У шаблона {TemplateId} не заполнен ExternalCounterpartyId, сверка аккаунта пропущена",
					template.Id);
				return Task.FromResult(Result.Success());
			}

			if(!Guid.TryParse(recurrentPaymentData.AccountId, out var accountExternalId))
			{
				_logger.LogWarning("AccountId '{AccountId}' не является корректным Guid, сверка аккаунта пропущена",
					recurrentPaymentData.AccountId);
				return Task.FromResult(Result.Success());
			}

			if(accountExternalId != template.ExternalCounterpartyId.Value)
			{
				_logger.LogWarning(
					"AccountId '{AccountId}' не совпадает с ExternalCounterpartyId шаблона {TemplateId}: '{TemplateExternalId}'",
					recurrentPaymentData.AccountId,
					template.Id,
					template.ExternalCounterpartyId);

				return Task.FromResult(Result.Failure(OnlineOrderErrors.PaymentByToken.AccountIdMismatch));
			}

			return Task.FromResult(Result.Success());
		}
	}
}
