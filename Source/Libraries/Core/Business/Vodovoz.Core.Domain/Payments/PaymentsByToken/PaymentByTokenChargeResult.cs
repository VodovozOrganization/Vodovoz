using System;

namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Результат попытки списания средств по токену
	/// </summary>
	public class PaymentByTokenChargeResult
	{
		private PaymentByTokenChargeResult(
			PaymentByTokenChargeOutcome outcome,
			long? transactionId,
			int? organizationId,
			string reasonCode,
			string acsUrl,
			string message,
			decimal amount,
			DateTime? paidDate = null)
		{
			Outcome = outcome;
			TransactionId = transactionId;
			OrganizationId = organizationId;
			ReasonCode = reasonCode;
			AcsUrl = acsUrl;
			Message = message;
			Amount = amount;
			PaidDate = paidDate;
		}

		public PaymentByTokenChargeOutcome Outcome { get; }
		public long? TransactionId { get; }
		public int? OrganizationId { get; }
		public string ReasonCode { get; }
		public string AcsUrl { get; }
		public string Message { get; }
		public decimal Amount { get; }
		public DateTime? PaidDate { get; }

		public static PaymentByTokenChargeResult Charged(long transactionId, int organizationId, decimal amount, DateTime paidDate)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.Charged,
				transactionId,
				organizationId,
				null,
				null,
				null,
				amount,
				paidDate);

		public static PaymentByTokenChargeResult Declined(int organizationId, string reasonCode, string message)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.Declined,
				null,
				organizationId,
				reasonCode,
				null,
				message,
				0);

		public static PaymentByTokenChargeResult ThreeDsRequired(int organizationId, string acsUrl)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.ThreeDsRequired,
				null,
				organizationId,
				null,
				acsUrl,
				null,
				0);

		public static PaymentByTokenChargeResult TechnicalError(string message, int? organizationId = null)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.TechnicalError,
				null,
				organizationId,
				null,
				null,
				message,
				0);
	}
}
