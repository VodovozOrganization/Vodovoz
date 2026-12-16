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
		public Result ValidateFormat(TemplatePaymentByTokenData paymentByTokenData)
		{
			if(paymentByTokenData is null)
			{
				_logger.LogWarning("Данные платежа по токену не переданы при привязке к шаблону {TemplateId}",
					null);
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyPaymentByToken);
			}

			if(string.IsNullOrWhiteSpace(paymentByTokenData.Token))
			{
				_logger.LogWarning("Пустой сохранённый токен при привязке");
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyToken);
			}

			if(string.IsNullOrWhiteSpace(paymentByTokenData.AccountId))
			{
				_logger.LogWarning("Пустой accountId сохранённого токена при привязке");
				return Result.Failure(OnlineOrderErrors.PaymentByToken.IsEmptyAccountId);
			}

			return Result.Success();
		}

		/// <inheritdoc />
		public Task<Result> ValidateCounterpartyAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			TemplatePaymentByTokenData paymentByTokenData,
			CancellationToken cancellationToken)
		{
			if(template.ExternalCounterpartyId is null)
			{
				_logger.LogWarning("У шаблона {TemplateId} не заполнен ExternalCounterpartyId, сверка аккаунта пропущена",
					template.Id);
				return Task.FromResult(Result.Success());
			}

			if(!Guid.TryParse(paymentByTokenData.AccountId, out var accountExternalId))
			{
				_logger.LogWarning("AccountId '{AccountId}' не является корректным Guid, сверка аккаунта пропущена",
					paymentByTokenData.AccountId);
				return Task.FromResult(Result.Success());
			}

			if(accountExternalId != template.ExternalCounterpartyId.Value)
			{
				_logger.LogWarning(
					"AccountId '{AccountId}' не совпадает с ExternalCounterpartyId шаблона {TemplateId}: '{TemplateExternalId}'",
					paymentByTokenData.AccountId,
					template.Id,
					template.ExternalCounterpartyId);

				return Task.FromResult(Result.Failure(OnlineOrderErrors.PaymentByToken.AccountIdMismatch));
			}

			return Task.FromResult(Result.Success());
		}
	}
}
