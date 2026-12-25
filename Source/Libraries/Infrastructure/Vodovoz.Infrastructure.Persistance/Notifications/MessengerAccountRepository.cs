using System.Collections.Generic;
using System.Linq;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Notifications;
using Vodovoz.EntityRepositories.Notifications;

namespace Vodovoz.Infrastructure.Persistance.Notifications
{
	internal sealed class MessengerAccountRepository : IMessengerAccountRepository
	{
		/// <inheritdoc/>
		public IReadOnlyDictionary<NotificationChannelKind, string> GetActiveAccountsByPhone(IUnitOfWork uow, string phone)
		{
			var normalizedPhone = NormalizePhone(phone);

			if(normalizedPhone is null)
			{
				return new Dictionary<NotificationChannelKind, string>();
			}

			return ToAccountsDictionary(
				uow.Session.Query<MessengerAccount>()
					.Where(x => x.Phone == normalizedPhone
						&& x.IsActive
						&& x.ConsentRevokedAt == null
						&& x.ExternalUserId != null));
		}

		/// <inheritdoc/>
		public IReadOnlyDictionary<NotificationChannelKind, string> GetActiveAccountsByCounterparty(
			IUnitOfWork uow,
			int counterpartyId) =>
			ToAccountsDictionary(
				uow.Session.Query<MessengerAccount>()
					.Where(x => x.Counterparty != null
						&& x.Counterparty.Id == counterpartyId
						&& x.IsActive
						&& x.ConsentRevokedAt == null
						&& x.ExternalUserId != null));

		/// <inheritdoc/>
		public MessengerAccount GetByChannelAndExternalUserId(
			IUnitOfWork uow,
			NotificationChannelKind channelKind,
			string externalUserId) =>
			uow.Session.Query<MessengerAccount>()
				.Where(x => x.ChannelKind == channelKind && x.ExternalUserId == externalUserId)
				.FirstOrDefault();

		/// <inheritdoc/>
		public IReadOnlyList<MessengerAccount> GetByPhone(IUnitOfWork uow, string phone)
		{
			var normalizedPhone = NormalizePhone(phone);

			if(normalizedPhone is null)
			{
				return new List<MessengerAccount>();
			}

			return uow.Session.Query<MessengerAccount>()
				.Where(x => x.Phone == normalizedPhone)
				.ToList();
		}

		/// <inheritdoc/>
		public bool HasAccountsByPhone(IUnitOfWork uow, string phone)
		{
			var normalizedPhone = NormalizePhone(phone);

			if(normalizedPhone is null)
			{
				return false;
			}

			return uow.Session.Query<MessengerAccount>()
				.Any(x => x.Phone == normalizedPhone);
		}

		private static IReadOnlyDictionary<NotificationChannelKind, string> ToAccountsDictionary(
			IEnumerable<MessengerAccount> accounts)
		{
			var result = new Dictionary<NotificationChannelKind, string>();

			foreach(var account in accounts)
			{
				if(string.IsNullOrWhiteSpace(account.ExternalUserId))
				{
					continue;
				}

				result[account.ChannelKind] = account.ExternalUserId;
			}

			return result;
		}

		/// <summary>
		/// Приводит номер к виду 10 цифр без кода страны: 9991234567
		/// </summary>
		private static string NormalizePhone(string phone)
		{
			if(string.IsNullOrWhiteSpace(phone))
			{
				return null;
			}

			var digits = new string(phone.Where(char.IsDigit).ToArray());

			if(digits.Length == 11 && (digits[0] == '7' || digits[0] == '8'))
			{
				return digits.Substring(1);
			}

			return digits.Length == 10 ? digits : null;
		}
	}
}
