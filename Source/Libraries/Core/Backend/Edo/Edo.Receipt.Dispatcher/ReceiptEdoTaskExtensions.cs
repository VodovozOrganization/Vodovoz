using System.Collections.Generic;
using System.Linq;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.TrueMark;

namespace Edo.Receipt.Dispatcher
{
	internal static class ReceiptEdoTaskExtensions
	{
		/// <summary>
		/// Групповые коды, указанные в фискальных документах задачи целиком
		/// </summary>
		public static IReadOnlyList<TrueMarkGroupCode> GetFiscalDocumentsGroupCodes(this ReceiptEdoTask receiptEdoTask) =>
			receiptEdoTask.FiscalDocuments
				.SelectMany(x => x.InventPositions)
				.Where(x => x.GroupCode != null)
				.Select(x => x.GroupCode)
				.ToList();

		/// <summary>
		/// Экземплярные коды, указанные в фискальных документах задачи поштучно
		/// </summary>
		public static IReadOnlyList<TrueMarkIdentificationCode> GetFiscalDocumentsIndividualCodes(this ReceiptEdoTask receiptEdoTask) =>
			receiptEdoTask.FiscalDocuments
				.SelectMany(x => x.InventPositions)
				.Where(x => x.EdoTaskItem != null)
				.Select(x => x.EdoTaskItem.ProductCode?.ResultCode)
				.Where(x => x != null)
				.Distinct()
				.ToList();
	}
}
