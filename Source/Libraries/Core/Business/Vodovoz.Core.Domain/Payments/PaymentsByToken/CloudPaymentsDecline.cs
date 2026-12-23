using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;
using QS.DomainModel.Entity.EntityPermissions;
using QS.HistoryLog;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Справочник кодов отказов CloudPayments
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "Отказы CloudPayments",
		Nominative = "Отказ CloudPayments",
		Prepositional = "Отказе CloudPayments",
		PrepositionalPlural = "Отказах CloudPayments"
	)]
	[HistoryTrace]
	[EntityPermission]
	public class CloudPaymentsDecline : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private string _code;
		private CloudPaymentsDeclineType _declineType;
		private string _clientMessage;

		/// <summary>
		/// Идентификатор
		/// </summary>
		[Display(Name = "Идентификатор")]
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		/// <summary>
		/// Код отказа CloudPayments (например "5051")
		/// </summary>
		[Display(Name = "Код отказа")]
		public virtual string Code
		{
			get => _code;
			set => SetField(ref _code, value);
		}

		/// <summary>
		/// Тип отказа (мягкий/жесткий)
		/// </summary>
		[Display(Name = "Тип отказа")]
		public virtual CloudPaymentsDeclineType DeclineType
		{
			get => _declineType;
			set => SetField(ref _declineType, value);
		}

		/// <summary>
		/// Текст для клиента (например "недостаточно средств или превышен лимит по карте")
		/// </summary>
		[Display(Name = "Текст для клиента")]
		public virtual string ClientMessage
		{
			get => _clientMessage;
			set => SetField(ref _clientMessage, value);
		}

		public static CloudPaymentsDecline Create(
			string code,
			CloudPaymentsDeclineType declineType,
			string clientMessage)
		{
			return new CloudPaymentsDecline
			{
				Code = code,
				DeclineType = declineType,
				ClientMessage = clientMessage
			};
		}
	}
}
