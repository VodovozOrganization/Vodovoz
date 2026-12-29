using System;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Сопоставляет статусы Диадока со статусами ЭДО
	/// </summary>
	public static class DiadocDocflowStatusMapper
	{
		/// <summary>
		/// Преобразует важность статуса Диадока в статус документооборота
		/// </summary>
		public static EdoDocFlowStatus MapStatus(string severity)
		{
			switch(severity)
			{
				case "Success":
					return EdoDocFlowStatus.Succeed;
				case "Warning":
					// Для Диадока Warning означает ожидание действия (например, подписи контрагента),
					// а не завершение с замечанием, как у Такскома.
					return EdoDocFlowStatus.WaitingForSignature;
				case "Error":
					return EdoDocFlowStatus.Error;
				default:
					return EdoDocFlowStatus.InProgress;
			}
		}

		/// <summary>
		/// Учитывает статус аннулирования документооборота
		/// </summary>
		public static EdoDocFlowStatus? MapRevocationStatus(string revocationStatus)
		{
			switch(revocationStatus)
			{
				case "RevocationAccepted":
					return EdoDocFlowStatus.Cancelled;
				case "RevocationIsRequestedByMe":
				case "RequestsMyRevocation":
					return EdoDocFlowStatus.WaitingForCancellation;
				default:
					return null;
			}
		}

		/// <summary>
		/// Преобразует статус обработки документа в ГИС МТ «Честный ЗНАК» в статус прослеживаемости
		/// </summary>
		public static TrueMarkTraceabilityStatus? MapTrueMarkStatus(string namedId)
		{
			if(string.IsNullOrWhiteSpace(namedId))
			{
				return null;
			}

			var isCancellation = namedId.EndsWith("Cancel", StringComparison.OrdinalIgnoreCase);

			if(namedId.StartsWith("SuccessProcessed", StringComparison.OrdinalIgnoreCase))
			{
				return isCancellation
					? TrueMarkTraceabilityStatus.CancellationAccepted
					: TrueMarkTraceabilityStatus.Accepted;
			}

			if(namedId.StartsWith("ProcessingError", StringComparison.OrdinalIgnoreCase))
			{
				return isCancellation
					? TrueMarkTraceabilityStatus.CancellationRejected
					: TrueMarkTraceabilityStatus.Rejected;
			}

			return null;
		}

		/// <summary>
		/// Преобразует статус документооборота в статус исходящего документа ЭДО
		/// </summary>
		public static EdoDocumentStatus MapEdoDocumentStatus(EdoDocFlowStatus state)
		{
			switch(state)
			{
				case EdoDocFlowStatus.Succeed:
					return EdoDocumentStatus.Succeed;
				case EdoDocFlowStatus.Sent:
					return EdoDocumentStatus.Sent;
				case EdoDocFlowStatus.Warning:
					return EdoDocumentStatus.Warning;
				case EdoDocFlowStatus.Error:
					return EdoDocumentStatus.Error;
				case EdoDocFlowStatus.Cancelled:
					return EdoDocumentStatus.Cancelled;
				case EdoDocFlowStatus.WaitingForCancellation:
					return EdoDocumentStatus.WaitingForCancellation;
				case EdoDocFlowStatus.NotAccepted:
					return EdoDocumentStatus.NotAccepted;
				case EdoDocFlowStatus.CompletedWithDivergences:
					return EdoDocumentStatus.CompletedWithDivergences;
				case EdoDocFlowStatus.AmendmentRequested:
					return EdoDocumentStatus.AmendmentRequested;
				case EdoDocFlowStatus.WaitingForSignature:
					return EdoDocumentStatus.WaitingForSignature;
				case EdoDocFlowStatus.NotStarted:
					return EdoDocumentStatus.NotStarted;
				default:
					return EdoDocumentStatus.InProgress;
			}
		}
	}
}
