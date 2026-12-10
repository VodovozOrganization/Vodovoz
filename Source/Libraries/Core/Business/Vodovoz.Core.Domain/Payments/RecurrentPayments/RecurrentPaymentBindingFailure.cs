using System;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;
using QS.HistoryLog;

namespace Vodovoz.Core.Domain.Payments.RecurrentPayments
{
	/// <summary>
	/// Журнал клиентских инцидентов привязки рекуррентного платежа.
	/// Форматные провалы (пустой token/accountId) сюда не пишутся - только логирование.
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Инциденты привязки рекуррентных платежей",
		Nominative = "Инцидент привязки рекуррентного платежа",
		Prepositional = "Инциденте привязки рекуррентного платежа",
		PrepositionalPlural = "Инцидентах привязки рекуррентных платежей"
	)]
	[HistoryTrace]
	public class RecurrentPaymentBindingFailure : PropertyChangedBase, IDomainObject
	{
		/// <summary>
		/// Идентификатор
		/// </summary>
		[Display(Name = "Идентификатор")]
		public virtual int Id { get; set; }

		/// <summary>
		/// Идентификатор шаблона автозаказа
		/// </summary>
		[Display(Name = "Идентификатор шаблона автозаказа")]
		public virtual int OnlineOrderTemplateId { get; set; }

		/// <summary>
		/// Идентификатор онлайн заказа, из которого пришла привязка (для аудита)
		/// </summary>
		[Display(Name = "Идентификатор онлайн заказа")]
		public virtual int? OnlineOrderId { get; set; }

		/// <summary>
		/// Внешний идентификатор контрагента шаблона
		/// </summary>
		[Display(Name = "Внешний идентификатор контрагента")]
		public virtual Guid? ExternalCounterpartyId { get; set; }

		/// <summary>
		/// AccountId из запроса на привязку
		/// </summary>
		[Display(Name = "Id аккаунта")]
		public virtual string AccountId { get; set; }

		/// <summary>
		/// Код инцидента
		/// </summary>
		[Display(Name = "Код инцидента")]
		public virtual RecurrentPaymentBindingFailureCode Code { get; set; }

		/// <summary>
		/// Дата и время инцидента
		/// </summary>
		[Display(Name = "Дата и время инцидента")]
		public virtual DateTime CreatedOn { get; set; }

		/// <summary>
		/// Дополнительные детали (без чувствительных данных - без токена)
		/// </summary>
		[Display(Name = "Детали")]
		public virtual string Details { get; set; }

		public static RecurrentPaymentBindingFailure Create(
			int onlineOrderTemplateId,
			int? onlineOrderId,
			Guid? externalCounterpartyId,
			string accountId,
			RecurrentPaymentBindingFailureCode code,
			DateTime createdOn,
			string details = null)
		{
			return new RecurrentPaymentBindingFailure
			{
				OnlineOrderTemplateId = onlineOrderTemplateId,
				OnlineOrderId = onlineOrderId,
				ExternalCounterpartyId = externalCounterpartyId,
				AccountId = accountId,
				Code = code,
				CreatedOn = createdOn,
				Details = details
			};
		}
	}
}
