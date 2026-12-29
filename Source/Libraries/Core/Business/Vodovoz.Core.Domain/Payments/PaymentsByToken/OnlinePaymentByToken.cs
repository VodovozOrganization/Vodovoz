using System;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;
using QS.HistoryLog;
using Vodovoz.Core.Domain.Clients;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Онлайн платеж по токену
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Онлайн платежи по токену",
		Nominative = "Онлайн платеж по токену",
		Prepositional = "Онлайн платеже по токену",
		PrepositionalPlural = "Онлайн платежах по токену"
	)]
	[HistoryTrace]
	public class OnlinePaymentByToken : PropertyChangedBase, IDomainObject
	{
		private string _token;
		private string _accountId;
		private string _cardLastFour;
		private string _cardType;
		private Guid? _externalCounterpartyId;
		private int _onlineOrderTemplateId;
		private int _organizationId;
		private Source _source;
		private TokenState _state;

		/// <summary>
		/// Идентификатор
		/// </summary>
		[Display(Name = "Идентификатор")]
		public virtual int Id { get; set; }
		
		/// <summary>
		/// Идентификатор шаблона онлайн заказа
		/// </summary>
		[Display(Name = "Идентификатор шаблона онлайн заказа")]
		public virtual int OnlineOrderTemplateId
		{
			get => _onlineOrderTemplateId;
			set => SetField(ref _onlineOrderTemplateId, value);
		}

		/// <summary>
		/// Идентификатор организации
		/// </summary>
		[Display(Name = "Идентификатор организации")]
		public virtual int OrganizationId
		{
			get => _organizationId;
			set => SetField(ref _organizationId, value);
		}
		
		/// <summary>
		/// Идентификатор внешнего клиента/пользователя
		/// </summary>
		[Display(Name = "Идентификатор внешнего клиента/пользователя")]
		public virtual Guid? ExternalCounterpartyId
		{
			get => _externalCounterpartyId;
			set => SetField(ref _externalCounterpartyId, value);
		}

		/// <summary>
		/// Источник(ИПЗ)
		/// </summary>
		[Display(Name = "ИПЗ")]
		public virtual Source Source
		{
			get => _source;
			set => SetField(ref _source, value);
		}

		/// <summary>
		/// Сохранённый токен
		/// </summary>
		[Display(Name = "Токен")]
		[IgnoreHistoryTrace]
		public virtual string Token
		{
			get => _token;
			set => SetField(ref _token, value);
		}

		/// <summary>
		/// ID аккаунта
		/// </summary>
		[Display(Name = "ID аккаунта")]
		public virtual string AccountId
		{
			get => _accountId;
			set => SetField(ref _accountId, value);
		}

		/// <summary>
		/// Последние 4 цифры карты
		/// </summary>
		[Display(Name = "Последние 4 цифры карты")]
		public virtual string CardLastFour
		{
			get => _cardLastFour;
			set => SetField(ref _cardLastFour, value);
		}

		/// <summary>
		/// Тип карты(Мир, Виза и т.д.)
		/// </summary>
		[Display(Name = "Тип карты")]
		public virtual string CardType
		{
			get => _cardType;
			set => SetField(ref _cardType, value);
		}
		
		/// <summary>
		/// Состояние токена
		/// </summary>
		[Display(Name = "Состояние токена")]
		public virtual TokenState State
		{
			get => _state;
			set => SetField(ref _state, value);
		}

		internal static OnlinePaymentByToken Create(
			Source source,
			int templateId,
			int organizationId,
			Guid? externalCounterpartyId,
			TemplatePaymentByTokenData paymentByTokenData) =>
			new OnlinePaymentByToken
			{
				Source = source,
				OnlineOrderTemplateId = templateId,
				OrganizationId = organizationId,
				ExternalCounterpartyId = externalCounterpartyId,
				Token = paymentByTokenData.Token,
				AccountId = paymentByTokenData.AccountId,
				CardType = paymentByTokenData.CardType,
				CardLastFour = paymentByTokenData.CardLastFour,
				State = TokenState.Attached
			};
	}
}
