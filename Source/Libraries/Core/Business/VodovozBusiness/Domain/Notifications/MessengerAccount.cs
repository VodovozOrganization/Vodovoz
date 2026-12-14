using System;
using Notifications.Delivery;
using QS.DomainModel.Entity;
using QS.HistoryLog;
using Vodovoz.Domain.Client;

namespace Vodovoz.Domain.Notifications
{
	/// <summary>
	/// Привязка клиента к мессенджеру: по ней каскад понимает, куда отправлять уведомление в конкретном канале.
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "привязки клиентов к мессенджерам",
		Nominative = "привязка клиента к мессенджеру")]
	[HistoryTrace]
	public class MessengerAccount : PropertyChangedBase, IDomainObject
	{
		private NotificationChannelKind channelKind;
		private string externalUserId;
		private string phone;
		private Counterparty counterparty;
		private bool isActive;
		private DateTime createdAt;
		private DateTime? consentGivenAt;
		private DateTime? consentRevokedAt;
		private string consentVersion;

		public virtual int Id { get; set; }

		/// <summary>
		/// Канал, к которому относится привязка
		/// </summary>
		public virtual NotificationChannelKind ChannelKind
		{
			get => channelKind;
			set => SetField(ref channelKind, value);
		}

		/// <summary>
		/// Идентификатор пользователя в мессенджере: chat_id, user_id, peer_id — то, что принимает API канала
		/// </summary>
		public virtual string ExternalUserId
		{
			get => externalUserId;
			set => SetField(ref externalUserId, value);
		}

		/// <summary>
		/// Номер телефона, который подтвердил клиент при привязке
		/// </summary>
		public virtual string Phone
		{
			get => phone;
			set => SetField(ref phone, value);
		}

		/// <summary>
		/// Контрагент, если привязка сделана из личного кабинета или по заказу
		/// </summary>
		public virtual Counterparty Counterparty
		{
			get => counterparty;
			set => SetField(ref counterparty, value);
		}

		/// <summary>
		/// Привязка действует: клиент не отписался и не удалил бота
		/// </summary>
		public virtual bool IsActive
		{
			get => isActive;
			set => SetField(ref isActive, value);
		}

		/// <summary>
		/// Когда привязка создана
		/// </summary>
		public virtual DateTime CreatedAt
		{
			get => createdAt;
			set => SetField(ref createdAt, value);
		}

		/// <summary>
		/// Когда клиент дал согласие на получение уведомлений в этом канале
		/// </summary>
		public virtual DateTime? ConsentGivenAt
		{
			get => consentGivenAt;
			set => SetField(ref consentGivenAt, value);
		}

		/// <summary>
		/// Когда клиент отозвал согласие
		/// </summary>
		public virtual DateTime? ConsentRevokedAt
		{
			get => consentRevokedAt;
			set => SetField(ref consentRevokedAt, value);
		}

		/// <summary>
		/// Версия текста согласия, которое показывали клиенту
		/// </summary>
		public virtual string ConsentVersion
		{
			get => consentVersion;
			set => SetField(ref consentVersion, value);
		}

		/// <summary>
		/// Привязка пригодна для отправки: активна и согласие не отозвано
		/// </summary>
		public virtual bool CanReceiveNotifications =>
			IsActive
			&& !string.IsNullOrWhiteSpace(ExternalUserId)
			&& !ConsentRevokedAt.HasValue;

		public override string ToString() =>
			$"{ChannelKind}: {ExternalUserId} ({Phone ?? "номер не указан"})";
	}
}
