using System;
using QS.DomainModel.Entity;
using QS.HistoryLog;
using Vodovoz.Domain.Client;

namespace Vodovoz.Domain.Notifications
{
	/// <summary>
	/// Одноразовый токен привязки клиента к мессенджеру: выдаётся в уже доверенном канале
	/// (SMS, письмо, личный кабинет) и гасится, когда клиент открыл бота по ссылке.
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "токены привязки к мессенджерам",
		Nominative = "токен привязки к мессенджеру")]
	[HistoryTrace]
	public class MessengerLinkToken : PropertyChangedBase, IDomainObject
	{
		private string token;
		private string phone;
		private Counterparty counterparty;
		private DateTime createdAt;
		private DateTime expiresAt;
		private DateTime? usedAt;

		public virtual int Id { get; set; }

		/// <summary>
		/// Значение токена, которое уходит в ссылке
		/// </summary>
		public virtual string Token
		{
			get => token;
			set => SetField(ref token, value);
		}

		/// <summary>
		/// Номер телефона клиента в нормализованном виде: 10 цифр без кода страны
		/// </summary>
		public virtual string Phone
		{
			get => phone;
			set => SetField(ref phone, value);
		}

		/// <summary>
		/// Контрагент, который привязывается к мессенджеру
		/// </summary>
		public virtual Counterparty Counterparty
		{
			get => counterparty;
			set => SetField(ref counterparty, value);
		}

		/// <summary>
		/// Когда токен выдан
		/// </summary>
		public virtual DateTime CreatedAt
		{
			get => createdAt;
			set => SetField(ref createdAt, value);
		}

		/// <summary>
		/// До какого времени токен действует
		/// </summary>
		public virtual DateTime ExpiresAt
		{
			get => expiresAt;
			set => SetField(ref expiresAt, value);
		}

		/// <summary>
		/// Когда токен был использован
		/// </summary>
		public virtual DateTime? UsedAt
		{
			get => usedAt;
			set => SetField(ref usedAt, value);
		}

		/// <summary>
		/// Токен ещё можно применить: не использован и не истёк
		/// </summary>
		public virtual bool IsUsable(DateTime now) => !UsedAt.HasValue && now <= ExpiresAt;

		public override string ToString() => $"{Token} (контрагент {Counterparty?.Id.ToString() ?? "не указан"})";
	}
}
