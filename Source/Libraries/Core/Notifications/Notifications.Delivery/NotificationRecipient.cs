using System;
using System.Collections.Generic;

namespace Notifications.Delivery
{
	/// <summary>
	/// Получатель уведомления: номер телефона и привязки к мессенджерам.
	/// </summary>
	public sealed class NotificationRecipient
	{
		private readonly IReadOnlyDictionary<NotificationChannelKind, string> _messengerAccounts;

		/// <summary>
		/// Создаёт получателя
		/// </summary>
		/// <param name="phoneNumber">Номер телефона в формате, пригодном для отправки</param>
		/// <param name="counterpartyId">Код контрагента, если получатель — клиент</param>
		/// <param name="messengerAccounts">
		/// Привязки получателя к мессенджерам: канал → идентификатор чата или пользователя.
		/// Для каналов, работающих по номеру телефона, привязка не нужна.
		/// </param>
		/// <param name="email">Адрес электронной почты получателя</param>
		/// <param name="phoneRegisteredInMessengerAccounts">
		/// Номер получателя есть в messenger_accounts (хотя бы в одной строке, независимо от активности)
		/// </param>
		public NotificationRecipient(
			string phoneNumber = null,
			int? counterpartyId = null,
			IReadOnlyDictionary<NotificationChannelKind, string> messengerAccounts = null,
			string email = null,
			bool phoneRegisteredInMessengerAccounts = false)
		{
			PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber;
			CounterpartyId = counterpartyId;
			Email = string.IsNullOrWhiteSpace(email) ? null : email;
			PhoneRegisteredInMessengerAccounts = phoneRegisteredInMessengerAccounts;
			_messengerAccounts = messengerAccounts
				?? new Dictionary<NotificationChannelKind, string>();
		}

		/// <summary>
		/// Номер телефона получателя, если известен
		/// </summary>
		public string PhoneNumber { get; }

		/// <summary>
		/// Код контрагента, если получатель — клиент
		/// </summary>
		public int? CounterpartyId { get; }

		/// <summary>
		/// Есть ли у получателя номер телефона
		/// </summary>
		public bool HasPhoneNumber => PhoneNumber != null;

		/// <summary>
		/// Номер получателя есть в messenger_accounts (независимо от is_active)
		/// </summary>
		public bool PhoneRegisteredInMessengerAccounts { get; }

		/// <summary>
		/// Адрес электронной почты получателя, если известен
		/// </summary>
		public string Email { get; }

		/// <summary>
		/// Есть ли у получателя адрес электронной почты
		/// </summary>
		public bool HasEmail => Email != null;

		/// <summary>
		/// Возвращает идентификатор получателя в мессенджере или <c>null</c>, если привязки нет
		/// </summary>
		public string GetMessengerAccount(NotificationChannelKind channelKind) =>
			_messengerAccounts.TryGetValue(channelKind, out var accountId)
				? accountId
				: null;

		/// <summary>
		/// Проверяет, есть ли привязка к указанному мессенджеру
		/// </summary>
		public bool HasMessengerAccount(NotificationChannelKind channelKind) =>
			!string.IsNullOrWhiteSpace(GetMessengerAccount(channelKind));

		/// <summary>
		/// Есть ли привязки хотя бы к одному мессенджеру
		/// </summary>
		public bool HasAnyMessengerAccount => _messengerAccounts.Count > 0;

		/// <summary>
		/// Создаёт получателя без привязок к мессенджерам
		/// </summary>
		public static NotificationRecipient ByPhone(string phoneNumber, int? counterpartyId = null) =>
			new NotificationRecipient(phoneNumber, counterpartyId);

		/// <summary>
		/// Создаёт получателя, которому уведомление доставляется только по электронной почте
		/// </summary>
		public static NotificationRecipient ByEmail(string email) =>
			new NotificationRecipient(email: email);

		/// <inheritdoc/>
		public override string ToString() =>
			PhoneNumber is null
				? $"Контрагент {CounterpartyId?.ToString() ?? "неизвестен"}, без номера"
				: PhoneNumber;
	}
}
