using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Rules.Edo;

namespace Edo.Problems.Custom.Sources
{
	/// <summary>
	/// Ошибка отправки документа в Диадок
	/// </summary>
	public class DiadocDocumentSendingFail : EdoTaskProblemCustomSource
	{
		public override string Name => "Custom.DiadocDocumentSendingFail";
		public override string Message => "Ошибка при попытке отправки документа в Диадок";
		public override string Description => "Не удалось отправить документ в Диадок";
		public override string Recommendation => "Проверьте доступность сервера Диадока, наличие подписи и повторите отправку";
		public override EdoProblemImportance Importance => EdoProblemImportance.Problem;

		/// <inheritdoc />
		public override bool ShouldUpdateTaskStatus(EdoTask edoTask) =>
			edoTask.TaskType != EdoTaskType.Transfer
			|| !TransferEdoTaskCancellationRule.IsCancelledOrCancelling(edoTask.Status);
	}
}
