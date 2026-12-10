namespace VodovozBusiness.Services.Payments.RecurrentPayments
{
	/// <summary>
	/// Результат попытки рекуррентного списания средств
	/// </summary>
	public class RecurrentPaymentChargeResult
	{
		private RecurrentPaymentChargeResult(
			RecurrentPaymentChargeOutcome outcome,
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

		public RecurrentPaymentChargeOutcome Outcome { get; }
		public long? TransactionId { get; }
		public string ReasonCode { get; }
		public string AcsUrl { get; }
		public string Message { get; }
		public decimal Amount { get; }

		public static RecurrentPaymentChargeResult Charged(long transactionId, decimal amount)
			=> new RecurrentPaymentChargeResult(
				RecurrentPaymentChargeOutcome.Charged,
				transactionId,
				null,
				null,
				null,
				amount);

		public static RecurrentPaymentChargeResult Declined(string reasonCode, string message)
			=> new RecurrentPaymentChargeResult(
				RecurrentPaymentChargeOutcome.Declined,
				null,
				reasonCode,
				null,
				message,
				0);

		public static RecurrentPaymentChargeResult ThreeDsRequired(string acsUrl)
			=> new RecurrentPaymentChargeResult(
				RecurrentPaymentChargeOutcome.ThreeDsRequired,
				null,
				null,
				acsUrl,
				null,
				0);

		public static RecurrentPaymentChargeResult TechnicalError(string message)
			=> new RecurrentPaymentChargeResult(
				RecurrentPaymentChargeOutcome.TechnicalError,
				null,
				null,
				null,
				message,
				0);
	}
}
