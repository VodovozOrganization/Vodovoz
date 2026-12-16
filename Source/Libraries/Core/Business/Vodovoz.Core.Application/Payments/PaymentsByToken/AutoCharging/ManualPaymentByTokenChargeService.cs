using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using ResourceLocker.Library.Factories;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Errors.Payments;
using VodovozBusiness.Services.Payments.PaymentsByToken;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken.AutoCharging
{
	/// <inheritdoc cref="IManualPaymentByTokenChargeService"/>
	public class ManualPaymentByTokenChargeService : IManualPaymentByTokenChargeService
	{
		private const string ResourceKeyFormat = "autoorder-charge-onlineorder-{0}";

		private const int DefaultLockTimeoutSeconds = 30;

		private readonly ILogger<ManualPaymentByTokenChargeService> _logger;
		private readonly IGenericRepository<OnlineOrder> _onlineOrderRepository;
		private readonly IGenericRepository<OnlinePaymentByToken> _recurrentPaymentRepository;
		private readonly IGenericRepository<PaymentByTokenChargeAttempt> _chargeAttemptRepository;
		private readonly IPaymentByTokenChargeService _chargeService;
		private readonly IPaymentByTokenDeclineResolver _declineResolver;
		private readonly IPaymentByTokenChargeSuccessHandler _successHandler;
		private readonly IResourceLockerFactory _resourceLockerFactory;

		public ManualPaymentByTokenChargeService(
			ILogger<ManualPaymentByTokenChargeService> logger,
			IGenericRepository<OnlineOrder> onlineOrderRepository,
			IGenericRepository<OnlinePaymentByToken> recurrentPaymentRepository,
			IGenericRepository<PaymentByTokenChargeAttempt> chargeAttemptRepository,
			IPaymentByTokenChargeService chargeService,
			IPaymentByTokenDeclineResolver declineResolver,
			IPaymentByTokenChargeSuccessHandler successHandler,
			IResourceLockerFactory resourceLockerFactory)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_onlineOrderRepository = onlineOrderRepository ?? throw new ArgumentNullException(nameof(onlineOrderRepository));
			_recurrentPaymentRepository = recurrentPaymentRepository
				?? throw new ArgumentNullException(nameof(recurrentPaymentRepository));
			_chargeAttemptRepository = chargeAttemptRepository
				?? throw new ArgumentNullException(nameof(chargeAttemptRepository));
			_chargeService = chargeService ?? throw new ArgumentNullException(nameof(chargeService));
			_declineResolver = declineResolver ?? throw new ArgumentNullException(nameof(declineResolver));
			_successHandler = successHandler ?? throw new ArgumentNullException(nameof(successHandler));
			_resourceLockerFactory = resourceLockerFactory ?? throw new ArgumentNullException(nameof(resourceLockerFactory));
		}

		/// <inheritdoc/>
		public async Task<Result<ManualPaymentByTokenChargeResult>> ChargeAsync(
			IUnitOfWork uow,
			int onlineOrderId,
			int? employeeId,
			CancellationToken cancellationToken)
		{
			var onlineOrder = _onlineOrderRepository
				.Get(uow, x => x.Id == onlineOrderId)
				.FirstOrDefault();

			if(onlineOrder is null)
			{
				return Result.Failure<ManualPaymentByTokenChargeResult>(PaymentByTokenChargeErrors.TemplateNotFound);
			}

			var eligibilityResult = CheckEligibility(onlineOrder);

			if(eligibilityResult.IsFailure)
			{
				return Result.Failure<ManualPaymentByTokenChargeResult>(eligibilityResult.Errors.First());
			}

			var template = onlineOrder.Template;

			var lockTimeout = TimeSpan.FromSeconds(DefaultLockTimeoutSeconds);
			var resourceKey = string.Format(ResourceKeyFormat, onlineOrder.Id);
			await using var resourceLocker = _resourceLockerFactory.Create(resourceKey);

			var lockResult = await resourceLocker.TryLockResourceAsync(lockTimeout);

			if(!lockResult.IsSuccess)
			{
				return Result.Failure<ManualPaymentByTokenChargeResult>(PaymentByTokenChargeErrors.AnotherAttemptInProgress);
			}

			try
			{
				var attempts = (await GetOrderAttemptsAsync(uow, onlineOrder.Id, cancellationToken)).Value
					?? Enumerable.Empty<PaymentByTokenChargeAttempt>();

				var attemptNumber = attempts.Any() ? attempts.Max(x => x.AttemptNumber) + 1 : 1;

				var chargeResult = await _chargeService.TryChargeAsync(uow, onlineOrder, attemptNumber, cancellationToken);

				if(chargeResult.Outcome == PaymentByTokenChargeOutcome.Charged)
				{
					await _successHandler.HandleAsync(uow, onlineOrder, cancellationToken);
				}

				var dto = new ManualPaymentByTokenChargeResult
				{
					Outcome = chargeResult.Outcome,
					TransactionId = chargeResult.TransactionId,
					DeclineCode = chargeResult.ReasonCode,
					Message = chargeResult.Message
				};

				CloudPaymentsDecline decline = null;

				if(chargeResult.Outcome == PaymentByTokenChargeOutcome.Declined
					|| chargeResult.Outcome == PaymentByTokenChargeOutcome.ThreeDsRequired)
				{
					decline = await TryResolveDeclineAsync(uow, onlineOrder.Id, chargeResult, cancellationToken);
					dto.DeclineClientMessage = decline?.ClientMessage;
				}

				await SaveChargeAttemptSafelyAsync(
					uow, template, onlineOrder, attemptNumber, employeeId, chargeResult, decline, cancellationToken);

				return Result.Success(dto);
			}
			finally
			{
				await resourceLocker.ReleaseLockResourceAsync();
			}
		}

		private Result CheckEligibility(OnlineOrder onlineOrder)
		{
			if(onlineOrder.OnlineOrderPaymentStatus == OnlineOrderPaymentStatus.Paid)
			{
				return Result.Failure(PaymentByTokenChargeErrors.OrderAlreadyPaid);
			}

			if(onlineOrder.OnlineOrderStatus == OnlineOrderStatus.Canceled)
			{
				return Result.Failure(PaymentByTokenChargeErrors.OrderCanceled);
			}

			var template = onlineOrder.Template;

			if(template is null)
			{
				return Result.Failure(PaymentByTokenChargeErrors.TemplateNotFound);
			}

			var paymentTypeAllowed =
				onlineOrder.OnlineOrderPaymentType == OnlineOrderPaymentType.PaidOnline
				|| template.PaymentType == OnlineOrderTemplatePaymentType.PaidOnline
				|| template.PaymentType == OnlineOrderTemplatePaymentType.Sbp;

			if(!paymentTypeAllowed)
			{
				return Result.Failure(PaymentByTokenChargeErrors.InvalidPaymentType);
			}

			if(template.RecurrentPayment is null || string.IsNullOrWhiteSpace(template.RecurrentPayment.Token))
			{
				return Result.Failure(PaymentByTokenChargeErrors.NoToken);
			}

			return Result.Success();
		}

		private Task<Result<System.Collections.Generic.IEnumerable<PaymentByTokenChargeAttempt>>> GetOrderAttemptsAsync(
			IUnitOfWork uow,
			int onlineOrderId,
			CancellationToken cancellationToken) =>
			_chargeAttemptRepository.GetAsync(
				uow,
				x => x.OnlineOrderId == onlineOrderId,
				cancellationToken: cancellationToken);

		private async Task<CloudPaymentsDecline> TryResolveDeclineAsync(
			IUnitOfWork uow,
			int onlineOrderId,
			PaymentByTokenChargeResult chargeResult,
			CancellationToken cancellationToken)
		{
			try
			{
				return await _declineResolver.ResolveAsync(uow, chargeResult, cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Не удалось определить тип отказа для заказа {OnlineOrderId}", onlineOrderId);
				return null;
			}
		}

		private async Task SaveChargeAttemptSafelyAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			OnlineOrder onlineOrder,
			int attemptNumber,
			int? employeeId,
			PaymentByTokenChargeResult chargeResult,
			CloudPaymentsDecline decline,
			CancellationToken cancellationToken)
		{
			try
			{
				var attempt = PaymentByTokenChargeAttempt.Create(
					template.Id,
					onlineOrder.Id,
					attemptNumber,
					PaymentByTokenChargeAttemptInitiator.Manager,
					employeeId,
					onlineOrder.OnlineOrderSum,
					chargeResult.Outcome,
					AutoOrderChargingTime.MoscowNow);

				if(chargeResult.TransactionId.HasValue)
				{
					attempt.TransactionId = chargeResult.TransactionId;
				}

				if(decline != null)
				{
					attempt.Decline = decline;
				}

				if(chargeResult.Outcome == PaymentByTokenChargeOutcome.TechnicalError)
				{
					attempt.ErrorMessage = chargeResult.Message;
				}

				await uow.SaveAsync(attempt, cancellationToken: cancellationToken);
			}
			catch(OperationCanceledException)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Не удалось сохранить журнал ручной попытки списания для заказа {OnlineOrderId}", onlineOrder.Id);
			}
		}
	}
}
