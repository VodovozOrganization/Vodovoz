using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;
using Vodovoz.Core.Domain.Repositories;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments
{
	/// <inheritdoc cref="IRecurrentPaymentDeclineResolver" />
	public class RecurrentPaymentDeclineResolver : IRecurrentPaymentDeclineResolver
	{
		private const string _threeDsDeclineCode = "3DS";

		private readonly ILogger<RecurrentPaymentDeclineResolver> _logger;
		private readonly IGenericRepository<CloudPaymentsDecline> _declineRepository;

		public RecurrentPaymentDeclineResolver(
			ILogger<RecurrentPaymentDeclineResolver> logger,
			IGenericRepository<CloudPaymentsDecline> declineRepository)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_declineRepository = declineRepository ?? throw new ArgumentNullException(nameof(declineRepository));
		}

		/// <inheritdoc />
		public async Task<CloudPaymentsDecline> ResolveAsync(
			IUnitOfWork uow,
			RecurrentPaymentChargeResult chargeResult,
			CancellationToken cancellationToken)
		{
			// 3-D Secure всегда считается жестким отказом: отдельное значение справочника
			if(chargeResult.Outcome == RecurrentPaymentChargeOutcome.ThreeDsRequired)
			{
				return await GetOrCreateDeclineAsync(
					uow,
					_threeDsDeclineCode,
					CloudPaymentsDeclineType.Hard,
					"Требуется подтверждение операции держателем карты",
					cancellationToken);
			}

			var reasonCode = chargeResult.ReasonCode;
			
			return await GetOrCreateDeclineAsync(
				uow,
				reasonCode,
				CloudPaymentsDeclineType.Soft,
				$"Не удалось списать оплату (код отказа: {reasonCode})",
				cancellationToken);
		}

		private async Task<CloudPaymentsDecline> GetOrCreateDeclineAsync(
			IUnitOfWork uow,
			string code,
			CloudPaymentsDeclineType declineType,
			string clientMessage,
			CancellationToken cancellationToken)
		{
			var existingResult = await _declineRepository.GetAsync(
				uow,
				x => x.Code == code,
				cancellationToken: cancellationToken);

			var existing = existingResult.Value?.FirstOrDefault();
			
			if(existing != null)
			{
				return existing;
			}

			var decline = CloudPaymentsDecline.Create(code, declineType, clientMessage);
			await uow.SaveAsync(decline, cancellationToken: cancellationToken);

			return decline;
		}
	}
}
