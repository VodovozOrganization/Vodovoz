using System;
using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;
using QS.HistoryLog;

namespace Vodovoz.Core.Domain.Payments.RecurrentPayments
{
	/// <summary>
	/// Журнал попыток рекуррентного списания средств
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "Попытки рекуррентных списаний",
		Nominative = "Попытка рекуррентного списания",
		Prepositional = "Попытке рекуррентного списания",
		PrepositionalPlural = "Попытках рекуррентных списаний"
	)]
	[HistoryTrace]
	public class RecurrentPaymentChargeAttempt : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private int _templateId;
		private int? _onlineOrderId;
		private int _attemptNumber;
		private RecurrentPaymentChargeAttemptInitiator _initiator;
		private decimal _amount;
		private RecurrentPaymentChargeOutcome _result;
		private CloudPaymentsDecline _decline;
		private long? _transactionId;
		private string _errorMessage;
		private DateTime _createdOn;
		private int? _employeeInitiatorId;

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
		public virtual RecurrentPaymentChargeAttemptInitiator Initiator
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
		public virtual RecurrentPaymentChargeOutcome Result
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
		/// Идентификатор сотрудника инициатора
		/// </summary>
		[Display(Name = "Идентификатор сотрудника инициатора")]
		public virtual int? EmployeeInitiatorId
		{
			get => _employeeInitiatorId;
			set => SetField(ref _employeeInitiatorId, value);
		}

		public static RecurrentPaymentChargeAttempt Create(
			int templateId,
			int? onlineOrderId,
			int attemptNumber,
			RecurrentPaymentChargeAttemptInitiator initiator,
			int? employeeId,
			decimal amount,
			RecurrentPaymentChargeOutcome result,
			DateTime createdOn)
		{
			return new RecurrentPaymentChargeAttempt
			{
				TemplateId = templateId,
				OnlineOrderId = onlineOrderId,
				AttemptNumber = attemptNumber,
				Initiator = initiator,
				EmployeeInitiatorId = employeeId,
				Amount = amount,
				Result = result,
				CreatedOn = createdOn
			};
		}
	}
}
