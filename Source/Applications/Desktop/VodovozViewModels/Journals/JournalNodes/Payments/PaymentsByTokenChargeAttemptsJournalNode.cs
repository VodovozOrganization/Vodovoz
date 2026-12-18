using System;
using Core.Infrastructure;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;

namespace Vodovoz.ViewModels.Journals.JournalNodes.Payments
{
	public class PaymentsByTokenChargeAttemptsJournalNode
	{
		private string _initiatorText = null;
		private string _declineText = null;
		
		/// <summary>
		/// Идентификатор
		/// </summary>
		public int Id { get; set; }
		
		/// <summary>
		/// Дата и время попытки
		/// </summary>
		public DateTime CreatedAt { get; set; }
		
		/// <summary>
		/// Дата и время оплаты
		/// </summary>
		public DateTime? PaidDate { get; set; }
		
		/// <summary>
		/// Номер попытки
		/// </summary>
		public int Attempt { get; set; }
		
		/// <summary>
		/// Инициатор(сервис, менеджер)
		/// </summary>
		public PaymentByTokenChargeAttemptInitiator? Initiator { get; set; }
		
		/// <summary>
		/// Фамилия, инициалы сотрудника инициатора
		/// </summary>
		public string EmployeeInitiator { get; set; }
		
		/// <summary>
		/// Сумма
		/// </summary>
		public decimal Amount { get; set; }
		
		/// <summary>
		/// Результат
		/// </summary>
		public PaymentByTokenChargeOutcome Result { get; set; }
		
		/// <summary>
		/// Код отказа
		/// </summary>
		public virtual string Code { get; set; }
		
		/// <summary>
		/// Сообщение клиенту
		/// </summary>
		public virtual string ClientMessage { get; set; }
		
		/// <summary>
		/// Идентификатор транзакции
		/// </summary>
		public string TransactionId { get; set; }

		public string InitiatorText
		{
			get
			{
				if(_initiatorText == null)
				{
					switch(Initiator)
					{
						case PaymentByTokenChargeAttemptInitiator.Service:
							return PaymentByTokenChargeAttemptInitiator.Service.GetEnumDisplayName();
						case PaymentByTokenChargeAttemptInitiator.Manager:
							return EmployeeInitiator;
						default:
							return "Неизвестный";
					}
				}

				return _initiatorText;
			}
		}
		
		public string DeclineText
		{
			get
			{
				if(_declineText == null)
				{
					if(string.IsNullOrWhiteSpace(Code)
						&& string.IsNullOrWhiteSpace(ClientMessage))
					{
						_declineText = null;
					}
					else if(!string.IsNullOrWhiteSpace(Code)
							&& string.IsNullOrWhiteSpace(ClientMessage))
					{
						_declineText = $"Код: {Code}";
					}
					else if(string.IsNullOrWhiteSpace(Code)
						&& !string.IsNullOrWhiteSpace(ClientMessage))
					{
						_declineText = ClientMessage;
					}
					else
					{
						_declineText = $"Код: {Code}, сообщение: {ClientMessage}";
					}
				}

				return _declineText;
			}
		}
	}
}
