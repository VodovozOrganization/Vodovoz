using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Services.Payments.PaymentsByToken;

namespace Vodovoz.Core.Application.Payments.PaymentsByToken
{
	/// <inheritdoc cref="IPaymentByTokenBindingService"/>
	public class PaymentByTokenBindingService : IPaymentByTokenBindingService
	{
		private readonly ILogger<PaymentByTokenBindingService> _logger;
		private readonly ITokenProtector _tokenProtector;
		private readonly IPaymentByTokenDataValidator _validator;
		private readonly IGenericRepository<OnlinePaymentByToken> _paymentByTokenRepository;
		private readonly IGenericRepository<PaymentByTokenBindingFailure> _bindingFailureRepository;
		private readonly IPaymentByTokenOrganizationResolver _organizationResolver;

		public PaymentByTokenBindingService(
			ILogger<PaymentByTokenBindingService> logger,
			ITokenProtector tokenProtector,
			IPaymentByTokenDataValidator validator,
			IGenericRepository<OnlinePaymentByToken> paymentByTokenRepository,
			IGenericRepository<PaymentByTokenBindingFailure> bindingFailureRepository,
			IPaymentByTokenOrganizationResolver organizationResolver)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_tokenProtector = tokenProtector ?? throw new ArgumentNullException(nameof(tokenProtector));
			_validator = validator ?? throw new ArgumentNullException(nameof(validator));
			_paymentByTokenRepository = paymentByTokenRepository ?? throw new ArgumentNullException(nameof(paymentByTokenRepository));
			_bindingFailureRepository = bindingFailureRepository ?? throw new ArgumentNullException(nameof(bindingFailureRepository));
			_organizationResolver = organizationResolver ?? throw new ArgumentNullException(nameof(organizationResolver));
		}

		/// <inheritdoc />
		public async Task<Result> TryBindAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			TemplatePaymentByTokenData paymentByTokenData,
			CancellationToken cancellationToken)
		{
			// привязка возможна только для автозаказа с шаблоном и заполненным внешним контрагентом
			if(onlineOrder.Template is null)
			{
				return Result.Success();
			}

			var template = onlineOrder.Template;
			var failure = await CheckFailure(uow, onlineOrder, paymentByTokenData, template, cancellationToken);

			if(failure)
			{
				return Result.Success();
			}

			var organization = _organizationResolver.GetOrganizationForOnlineOrder(uow, onlineOrder);

			if(organization is null)
			{
				// привязка не отменяет обработку заказа; без организации токен не привязываем
				_logger.LogWarning(
					"Пропущена привязка платежа по токену: не удалось определить организацию для онлайн заказа {OnlineOrderId}",
					onlineOrder.Id);

				return Result.Success();
			}

			var protectedToken = _tokenProtector.Protect(paymentByTokenData.Token);

			var existingToken = await GetExistingAsync(uow, template.Id, cancellationToken);
			
			if(existingToken != null
				&& existingToken.Token == protectedToken)
			{
				return Result.Success();
			}

			if(existingToken is null)
			{
				var createdToken = OnlineOrderTemplate.CreatePaymentByToken(
					onlineOrder.Source,
					template.Id,
					organization.Id,
					template.ExternalCounterpartyId,
					paymentByTokenData);

				createdToken.Token = protectedToken;

				await uow.SaveAsync(createdToken, cancellationToken: cancellationToken);

				_logger.LogInformation(
					"Создан платеж по токену для шаблона {TemplateId}, онлайн заказ {OnlineOrderId}",
					template.Id,
					onlineOrder.Id);
			}
			else
			{
				existingToken.Token = protectedToken;
				existingToken.AccountId = paymentByTokenData.AccountId;
				existingToken.CardLastFour = paymentByTokenData.CardLastFour;
				existingToken.CardType = paymentByTokenData.CardType;
				existingToken.OrganizationId = organization.Id;
				
				// повторная привязка рабочей карты / СБП снимает проблему с токеном
				existingToken.State = TokenState.Attached;

				_logger.LogInformation(
					"Обновлен платеж по токену шаблона {TemplateId}, онлайн заказ {OnlineOrderId}",
					template.Id,
					onlineOrder.Id);
			}

			// первая привязка при подключении: шаблон ожидал токен → активен.
			// Остановленный шаблон на Active не переводим — статус остаётся Paused
			if(template.Status == OnlineOrderTemplateStatus.AwaitingPaymentToken)
			{
				template.Status = OnlineOrderTemplateStatus.Active;
			}
			
			await uow.SaveAsync(template, cancellationToken: cancellationToken);

			return Result.Success();
		}

		private async Task<bool> CheckFailure(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			TemplatePaymentByTokenData paymentByTokenData,
			OnlineOrderTemplate template,
			CancellationToken cancellationToken
			)
		{
			var formatResult = _validator.ValidateFormat(paymentByTokenData);
			if(formatResult.IsFailure)
			{
				return true;
			}

			var counterpartyResult = await _validator.ValidateCounterpartyAsync(uow, template, paymentByTokenData, cancellationToken);
			
			if(counterpartyResult.IsFailure)
			{
				await LogFailureAsync(
					uow,
					template.Id,
					onlineOrder.Id,
					template.ExternalCounterpartyId,
					paymentByTokenData.AccountId,
					PaymentByTokenBindingFailureCode.AccountIdMismatch,
					cancellationToken);

				return true;
			}

			// архивным шаблонам токены не привязываются
			if(template.IsArchive)
			{
				await LogFailureAsync(
					uow,
					template.Id,
					onlineOrder.Id,
					template.ExternalCounterpartyId,
					paymentByTokenData.AccountId,
					PaymentByTokenBindingFailureCode.TemplateArchived,
					cancellationToken);

				return true;
			}

			if(!template.NeedAdvancePayment())
			{
				await LogFailureAsync(
					uow,
					template.Id,
					onlineOrder.Id,
					template.ExternalCounterpartyId,
					paymentByTokenData.AccountId,
					PaymentByTokenBindingFailureCode.TemplatePostPayment,
					cancellationToken);

				return true;
			}

			return false;
		}

		private async Task<OnlinePaymentByToken> GetExistingAsync(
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

		private async Task LogFailureAsync(
			IUnitOfWork uow,
			int templateId,
			int onlineOrderId,
			Guid? externalCounterpartyId,
			string accountId,
			PaymentByTokenBindingFailureCode code,
			CancellationToken cancellationToken)
		{
			var failure = PaymentByTokenBindingFailure.Create(
				templateId,
				onlineOrderId,
				externalCounterpartyId,
				accountId,
				code,
				DateTime.Now);

			await uow.SaveAsync(failure, cancellationToken: cancellationToken);

			_logger.LogWarning(
				"Инцидент привязки платежа по токену {Code}: шаблон {TemplateId}, заказ {OnlineOrderId}",
				code,
				templateId,
				onlineOrderId);
		}
	}
}
