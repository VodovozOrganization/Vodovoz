using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Domain.Orders;
using VodovozBusiness.Services.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments
{
	/// <inheritdoc cref="IRecurrentPaymentBindingService"/>
	public class RecurrentPaymentBindingService : IRecurrentPaymentBindingService
	{
		private readonly ILogger<RecurrentPaymentBindingService> _logger;
		private readonly ITokenProtector _tokenProtector;
		private readonly IRecurrentPaymentDataValidator _validator;
		private readonly IGenericRepository<OnlineRecurrentPayment> _recurrentPaymentRepository;
		private readonly IGenericRepository<RecurrentPaymentBindingFailure> _bindingFailureRepository;

		public RecurrentPaymentBindingService(
			ILogger<RecurrentPaymentBindingService> logger,
			ITokenProtector tokenProtector,
			IRecurrentPaymentDataValidator validator,
			IGenericRepository<OnlineRecurrentPayment> recurrentPaymentRepository,
			IGenericRepository<RecurrentPaymentBindingFailure> bindingFailureRepository)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_tokenProtector = tokenProtector ?? throw new ArgumentNullException(nameof(tokenProtector));
			_validator = validator ?? throw new ArgumentNullException(nameof(validator));
			_recurrentPaymentRepository = recurrentPaymentRepository ?? throw new ArgumentNullException(nameof(recurrentPaymentRepository));
			_bindingFailureRepository = bindingFailureRepository ?? throw new ArgumentNullException(nameof(bindingFailureRepository));
		}

		/// <inheritdoc />
		public async Task<Result> TryBindAsync(
			IUnitOfWork uow,
			OnlineOrder onlineOrder,
			TemplateRecurrentPaymentData recurrentPaymentData,
			CancellationToken cancellationToken)
		{
			// привязка возможна только для автозаказа с шаблоном и заполненным внешним контрагентом
			if(onlineOrder.Template is null)
			{
				return Result.Success();
			}

			var template = onlineOrder.Template;

			// 1. форматная валидация - провал не отменяет обработку заказа, только логирование
			var formatResult = _validator.ValidateFormat(recurrentPaymentData);
			if(formatResult.IsFailure)
			{
				return Result.Success();
			}

			// 2. сверка аккаунта - клиентский инцидент, пишем в журнал
			var counterpartyResult = await _validator.ValidateCounterpartyAsync(uow, template, recurrentPaymentData, cancellationToken);
			
			if(counterpartyResult.IsFailure)
			{
				await LogFailureAsync(
					uow,
					template.Id,
					onlineOrder.Id,
					template.ExternalCounterpartyId,
					recurrentPaymentData.AccountId,
					RecurrentPaymentBindingFailureCode.AccountIdMismatch,
					cancellationToken);

				return Result.Success();
			}
			
			var protectedToken = _tokenProtector.Protect(recurrentPaymentData.Token);

			// 3. идемпотентность: токен уже привязан - пропускаем
			var existing = await GetExistingAsync(uow, template.Id, cancellationToken);
			if(existing != null
				&& existing.Token == protectedToken)
			{
				return Result.Success();
			}

			// 4. upsert: создаем или обновляем рекуррентный платеж шаблона
			if(existing == null)
			{
				var created = OnlineRecurrentPayment.Create(
					onlineOrder.Source,
					template.Id,
					template.ExternalCounterpartyId,
					recurrentPaymentData);

				created.Token = protectedToken;

				await uow.SaveAsync(created, cancellationToken: cancellationToken);

				_logger.LogInformation(
					"Создан рекуррентный платеж для шаблона {TemplateId}, онлайн заказ {OnlineOrderId}",
					template.Id,
					onlineOrder.Id);
			}
			else
			{
				existing.Token = protectedToken;
				existing.AccountId = recurrentPaymentData.AccountId;
				existing.CardLastFour = recurrentPaymentData.CardLastFour;
				existing.CardType = recurrentPaymentData.CardType;

				_logger.LogInformation(
					"Обновлен рекуррентный платеж шаблона {TemplateId}, онлайн заказ {OnlineOrderId}",
					template.Id,
					onlineOrder.Id);
			}

			await uow.SaveAsync(onlineOrder, cancellationToken: cancellationToken);
			return Result.Success();
		}

		private async Task<OnlineRecurrentPayment> GetExistingAsync(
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

		private async Task LogFailureAsync(
			IUnitOfWork uow,
			int templateId,
			int onlineOrderId,
			Guid? externalCounterpartyId,
			string accountId,
			RecurrentPaymentBindingFailureCode code,
			CancellationToken cancellationToken)
		{
			var failure = RecurrentPaymentBindingFailure.Create(
				templateId,
				onlineOrderId,
				externalCounterpartyId,
				accountId,
				code,
				DateTime.Now);

			await uow.SaveAsync(failure, cancellationToken: cancellationToken);

			_logger.LogWarning(
				"Инцидент привязки рекуррентного платежа {Code}: шаблон {TemplateId}, заказ {OnlineOrderId}",
				code,
				templateId,
				onlineOrderId);
		}
	}
}
