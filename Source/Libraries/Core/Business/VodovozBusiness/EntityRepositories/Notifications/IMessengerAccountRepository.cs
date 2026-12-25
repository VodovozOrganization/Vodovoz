using System.Collections.Generic;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Notifications;

namespace Vodovoz.EntityRepositories.Notifications
{
	/// <summary>
	/// Привязки клиентов к мессенджерам
	/// </summary>
	public interface IMessengerAccountRepository
	{
		/// <summary>
		/// Действующие привязки по номеру телефона: канал → идентификатор получателя в мессенджере.
		/// Номер сравнивается в нормализованном виде — 10 цифр без кода страны
		/// </summary>
		IReadOnlyDictionary<NotificationChannelKind, string> GetActiveAccountsByPhone(IUnitOfWork uow, string phone);

		/// <summary>
		/// Действующие привязки контрагента: канал → идентификатор получателя в мессенджере
		/// </summary>
		IReadOnlyDictionary<NotificationChannelKind, string> GetActiveAccountsByCounterparty(IUnitOfWork uow, int counterpartyId);

		/// <summary>
		/// Привязка по каналу и идентификатору получателя в мессенджере
		/// </summary>
		MessengerAccount GetByChannelAndExternalUserId(IUnitOfWork uow, NotificationChannelKind channelKind, string externalUserId);

		/// <summary>
		/// Все привязки по номеру телефона (телефон нормализуется до 10 цифр)
		/// </summary>
		IReadOnlyList<MessengerAccount> GetByPhone(IUnitOfWork uow, string phone);

		/// <summary>
		/// Есть ли в messenger_accounts хотя бы одна привязка с таким номером (независимо от активности)
		/// </summary>
		bool HasAccountsByPhone(IUnitOfWork uow, string phone);
	}
}
