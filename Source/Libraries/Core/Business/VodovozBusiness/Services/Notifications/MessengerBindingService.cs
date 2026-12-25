using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Notifications;
using Vodovoz.EntityRepositories;
using Vodovoz.EntityRepositories.Notifications;

namespace Vodovoz.Services.Notifications
{
	/// <summary>
	/// Привязывает мессенджеры к клиентам по одноразовому токену или по номеру телефона
	/// </summary>
	public class MessengerBindingService : IMessengerBindingService
	{
		private readonly IMessengerLinkTokenRepository _linkTokenRepository;
		private readonly IMessengerAccountRepository _messengerAccountRepository;
		private readonly IPhoneRepository _phoneRepository;

		public MessengerBindingService(
			IMessengerLinkTokenRepository linkTokenRepository,
			IMessengerAccountRepository messengerAccountRepository,
			IPhoneRepository phoneRepository)
		{
			_linkTokenRepository = linkTokenRepository ?? throw new ArgumentNullException(nameof(linkTokenRepository));
			_messengerAccountRepository =
				messengerAccountRepository ?? throw new ArgumentNullException(nameof(messengerAccountRepository));
			_phoneRepository = phoneRepository ?? throw new ArgumentNullException(nameof(phoneRepository));
		}

		/// <inheritdoc/>
		public async Task<MessengerBindingResult> BindByTokenAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			string token,
			string consentVersion,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(externalUserId) || string.IsNullOrWhiteSpace(token))
			{
				return MessengerBindingResult.InvalidRequest;
			}

			var linkToken = _linkTokenRepository.GetByToken(unitOfWork, token.Trim());

			if(linkToken is null)
			{
				return MessengerBindingResult.UnknownToken;
			}

			var now = DateTime.Now;

			if(!linkToken.IsUsable(now))
			{
				return MessengerBindingResult.TokenExpired;
			}

			linkToken.UsedAt = now;

			await SaveAccountAsync(
					unitOfWork,
					channelKind,
					externalUserId,
					linkToken.Counterparty,
					linkToken.Phone,
					consentVersion,
					now,
					cancellationToken)
				.ConfigureAwait(false);

			await unitOfWork.SaveAsync(linkToken, cancellationToken: cancellationToken).ConfigureAwait(false);

			return MessengerBindingResult.Bound;
		}

		/// <inheritdoc/>
		public async Task<MessengerBindingResult> BindByPhoneAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			string phone,
			string consentVersion,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(externalUserId))
			{
				return MessengerBindingResult.InvalidRequest;
			}

			var normalizedPhone = PhoneNumberNormalizer.Normalize(phone);

			if(normalizedPhone is null)
			{
				return MessengerBindingResult.InvalidRequest;
			}

			var counterparty = GetCounterpartyByPhone(unitOfWork, normalizedPhone);

			if(counterparty is null)
			{
				return MessengerBindingResult.PhoneNotFound;
			}

			await SaveAccountAsync(
					unitOfWork,
					channelKind,
					externalUserId,
					counterparty,
					normalizedPhone,
					consentVersion,
					DateTime.Now,
					cancellationToken)
				.ConfigureAwait(false);

			return MessengerBindingResult.Bound;
		}

		/// <inheritdoc/>
		public bool HasActiveBinding(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId)
		{
			if(string.IsNullOrWhiteSpace(externalUserId))
			{
				return false;
			}

			var account = _messengerAccountRepository.GetByChannelAndExternalUserId(
				unitOfWork,
				channelKind,
				externalUserId);

			return account != null && account.CanReceiveNotifications;
		}

		/// <inheritdoc/>
		public async Task UnbindAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(externalUserId))
			{
				return;
			}

			var account = _messengerAccountRepository.GetByChannelAndExternalUserId(
				unitOfWork,
				channelKind,
				externalUserId);

			if(account is null)
			{
				return;
			}

			account.IsActive = false;
			account.ConsentRevokedAt = DateTime.Now;

			await unitOfWork.SaveAsync(account, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		private Counterparty GetCounterpartyByPhone(IUnitOfWork unitOfWork, string normalizedPhone)
		{
			var phones = _phoneRepository.GetPhonesByNumber(unitOfWork, normalizedPhone);

			return phones?
				.Where(phone => phone.Counterparty != null && !phone.IsArchive)
				.Select(phone => phone.Counterparty)
				.FirstOrDefault();
		}

		private async Task SaveAccountAsync(
			IUnitOfWork unitOfWork,
			NotificationChannelKind channelKind,
			string externalUserId,
			Counterparty counterparty,
			string phone,
			string consentVersion,
			DateTime now,
			CancellationToken cancellationToken)
		{
			var account = _messengerAccountRepository.GetByChannelAndExternalUserId(
				unitOfWork,
				channelKind,
				externalUserId);

			if(account is null)
			{
				account = new MessengerAccount
				{
					ChannelKind = channelKind,
					ExternalUserId = externalUserId,
					CreatedAt = now
				};
			}

			account.Counterparty = counterparty;
			account.Phone = phone;
			account.IsActive = true;
			account.ConsentGivenAt = now;
			account.ConsentRevokedAt = null;
			account.ConsentVersion = consentVersion;

			await unitOfWork.SaveAsync(account, cancellationToken: cancellationToken).ConfigureAwait(false);
		}
	}
}
