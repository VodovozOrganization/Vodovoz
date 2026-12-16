namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Результат попытки рекуррентного списания средств
	/// </summary>
	public class PaymentByTokenChargeResult
	{
		private PaymentByTokenChargeResult(
			PaymentByTokenChargeOutcome outcome,
			long? transactionId,
			string reasonCode,
			string acsUrl,
			string message,
			decimal amount)
		{
			Outcome = outcome;
			TransactionId = transactionId;
			ReasonCode = reasonCode;
			AcsUrl = acsUrl;
			Message = message;
			Amount = amount;
		}

		public PaymentByTokenChargeOutcome Outcome { get; }
		public long? TransactionId { get; }
		public string ReasonCode { get; }
		public string AcsUrl { get; }
		public string Message { get; }
		public decimal Amount { get; }

		public static PaymentByTokenChargeResult Charged(long transactionId, decimal amount)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.Charged,
				transactionId,
				null,
				null,
				null,
				amount);

		public static PaymentByTokenChargeResult Declined(string reasonCode, string message)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.Declined,
				null,
				reasonCode,
				null,
				message,
				0);

		public static PaymentByTokenChargeResult ThreeDsRequired(string acsUrl)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.ThreeDsRequired,
				null,
				null,
				acsUrl,
				null,
				0);

		public static PaymentByTokenChargeResult TechnicalError(string message)
			=> new PaymentByTokenChargeResult(
				PaymentByTokenChargeOutcome.TechnicalError,
				null,
				null,
				null,
				message,
				0);
	}
}
