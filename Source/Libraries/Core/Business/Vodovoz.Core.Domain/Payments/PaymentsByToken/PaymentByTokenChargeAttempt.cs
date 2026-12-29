using System;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;
using QS.HistoryLog;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Журнал попыток списания средств по токену
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "Попытки списаний по токену",
		Nominative = "Попытка списания по токену",
		Prepositional = "Попытке списания по токену",
		PrepositionalPlural = "Попытках списаний по токену"
	)]
	[HistoryTrace]
	public class PaymentByTokenChargeAttempt : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private int _templateId;
		private int? _onlineOrderId;
		private int _attemptNumber;
		private PaymentByTokenChargeAttemptInitiator _initiator;
		private decimal _amount;
		private PaymentByTokenChargeOutcome _result;
		private CloudPaymentsDecline _decline;
		private long? _transactionId;
		private string _errorMessage;
		private DateTime _createdOn;
		private DateTime? _paidDate;
		private int? _employeeInitiatorId;
		private int? _organizationId;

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
		/// Идентификатор шаблона автозаказа
		/// </summary>
		[Display(Name = "Идентификатор шаблона автозаказа")]
		public virtual int TemplateId
		{
			get => _templateId;
			set => SetField(ref _templateId, value);
		}

		/// <summary>
		/// Идентификатор онлайн заказа (для аудита)
		/// </summary>
		[Display(Name = "Идентификатор онлайн заказа")]
		public virtual int? OnlineOrderId
		{
			get => _onlineOrderId;
			set => SetField(ref _onlineOrderId, value);
		}

		/// <summary>
		/// Номер попытки списания
		/// </summary>
		[Display(Name = "Номер попытки")]
		public virtual int AttemptNumber
		{
			get => _attemptNumber;
			set => SetField(ref _attemptNumber, value);
		}

		/// <summary>
		/// Инициатор списания
		/// </summary>
		[Display(Name = "Инициатор")]
		public virtual PaymentByTokenChargeAttemptInitiator Initiator
		{
			get => _initiator;
			set => SetField(ref _initiator, value);
		}

		/// <summary>
		/// Сумма списания
		/// </summary>
		[Display(Name = "Сумма")]
		public virtual decimal Amount
		{
			get => _amount;
			set => SetField(ref _amount, value);
		}

		/// <summary>
		/// Результат попытки
		/// </summary>
		[Display(Name = "Результат")]
		public virtual PaymentByTokenChargeOutcome Result
		{
			get => _result;
			set => SetField(ref _result, value);
		}

		/// <summary>
		/// Ссылка на запись справочника отказов (если был отказ)
		/// </summary>
		[Display(Name = "Отказ CloudPayments")]
		public virtual CloudPaymentsDecline Decline
		{
			get => _decline;
			set => SetField(ref _decline, value);
		}

		/// <summary>
		/// Идентификатор транзакции CloudPayments
		/// </summary>
		[Display(Name = "Идентификатор транзакции")]
		public virtual long? TransactionId
		{
			get => _transactionId;
			set => SetField(ref _transactionId, value);
		}

		/// <summary>
		/// Сообщение об ошибке (для технических сбоев)
		/// </summary>
		[Display(Name = "Сообщение об ошибке")]
		public virtual string ErrorMessage
		{
			get => _errorMessage;
			set => SetField(ref _errorMessage, value);
		}

		/// <summary>
		/// Дата и время попытки
		/// </summary>
		[Display(Name = "Дата и время попытки")]
		public virtual DateTime CreatedOn
		{
			get => _createdOn;
			set => SetField(ref _createdOn, value);
		}
		
		/// <summary>
		/// Дата и время оплаты
		/// </summary>
		[Display(Name = "Дата и время оплаты")]
		public virtual DateTime? PaidDate
		{
			get => _paidDate;
			set => SetField(ref _paidDate, value);
		}
		
		/// <summary>
		/// Идентификатор сотрудника инициатора
		/// </summary>
		[Display(Name = "Идентификатор сотрудника инициатора")]
		public virtual int? EmployeeInitiatorId
		{
			get => _employeeInitiatorId;
			set => SetField(ref _employeeInitiatorId, value);
		}
		
		/// <summary>
		/// Идентификатор организации, на которую была попытка списания
		/// </summary>
		[Display(Name = "Идентификатор организации")]
		public virtual int? OrganizationId
		{
			get => _organizationId;
			set => SetField(ref _organizationId, value);
		}

		public static PaymentByTokenChargeAttempt Create(
			int templateId,
			int? onlineOrderId,
			int attemptNumber,
			PaymentByTokenChargeAttemptInitiator initiator,
			int? employeeId,
			int? organizationId,
			decimal amount,
			PaymentByTokenChargeOutcome result,
			DateTime createdOn,
			DateTime? paidDate = null)
		{
			return new PaymentByTokenChargeAttempt
			{
				TemplateId = templateId,
				OnlineOrderId = onlineOrderId,
				AttemptNumber = attemptNumber,
				Initiator = initiator,
				EmployeeInitiatorId = employeeId,
				OrganizationId = organizationId,
				Amount = amount,
				Result = result,
				CreatedOn = createdOn,
				PaidDate = paidDate
			};
		}
	}
}
