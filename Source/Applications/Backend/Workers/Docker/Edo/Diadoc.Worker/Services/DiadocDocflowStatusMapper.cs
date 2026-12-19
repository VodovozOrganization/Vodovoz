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
					return EdoDocFlowStatus.Warning;
				case "Error":
					return EdoDocFlowStatus.Error;
				default:
					return EdoDocFlowStatus.InProgress;
			}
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
				default:
					return EdoDocumentStatus.InProgress;
			}
		}
	}
}
