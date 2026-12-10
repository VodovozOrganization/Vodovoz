namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Наборы статусов фискального документа ЭДО
	/// </summary>
	public static class FiscalDocumentStatuses
	{
		/// <summary>
		/// Статусы фискального документа, в которых он уже отправлен в кассу или завершён
		/// </summary>
		public static readonly FiscalDocumentStatus[] SentOrCompleted =
		{
			FiscalDocumentStatus.Queued,
			FiscalDocumentStatus.Pending,
			FiscalDocumentStatus.Printed,
			FiscalDocumentStatus.WaitForCallback,
			FiscalDocumentStatus.Completed
		};
	}
}
