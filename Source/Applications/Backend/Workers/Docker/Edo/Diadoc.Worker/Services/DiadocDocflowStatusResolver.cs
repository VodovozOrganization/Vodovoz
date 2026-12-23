using System.Linq;
using Diadoc.Api.Proto.Docflow;
using Vodovoz.Core.Domain.Documents;

namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Определяет итоговый статус документооборота по структурированным данным Диадока
	/// </summary>
	public static class DiadocDocflowStatusResolver
	{
		private const int AmendmentRequestedFlag = 1;

		/// <summary>
		/// Возвращает статус документооборота с учётом аннулирования, титулов, согласования и уточнений
		/// </summary>
		public static EdoDocFlowStatus Resolve(DocflowV5 docflow, string fallbackSeverity)
		{
			if(docflow == null)
			{
				return DiadocDocflowStatusMapper.MapStatus(fallbackSeverity);
			}

			var revocationState = DiadocDocflowStatusMapper.MapRevocationStatus(
				docflow.Revocation?.RevocationStatus.ToString());

			if(revocationState.HasValue)
			{
				return revocationState.Value;
			}

			var titleState = ResolveTitleState(docflow.Titles);

			if(titleState.HasValue)
			{
				return titleState.Value;
			}

			var resolutionState = ResolveResolutionState(docflow.Resolution);

			if(resolutionState.HasValue)
			{
				return resolutionState.Value;
			}

			if(docflow.AmendmentRequests?.Any(x => (x.AmendmentFlags & AmendmentRequestedFlag) != 0) == true)
			{
				// Уточнение — это не завершение с замечанием. Ближайший общий статус —
				// завершение с расхождением; дальнейшая бизнес-реакция решается consumer'ом.
				return EdoDocFlowStatus.CompletedWithDivergences;
			}

			return DiadocDocflowStatusMapper.MapStatus(fallbackSeverity);
		}

		private static EdoDocFlowStatus? ResolveTitleState(System.Collections.Generic.IEnumerable<TitleDocflow> titles)
		{
			if(titles == null)
			{
				return null;
			}

			var participantResponses = titles
				.Where(x => x?.ParticipantDocflows != null)
				.SelectMany(x => x.ParticipantDocflows)
				.Select(x => x?.Response)
				.Where(x => x != null)
				.ToList();

			if(participantResponses.Any(x => x.Status == TitleParticipantResponseStatusV5.TitleParticipantResponseStatusSignatureRejected))
			{
				return EdoDocFlowStatus.NotAccepted;
			}

			if(participantResponses.Any(x => x.Status == TitleParticipantResponseStatusV5.TitleParticipantResponseStatusInvalidSignature))
			{
				return EdoDocFlowStatus.Error;
			}

			var authorDocflows = titles
				.Select(x => x?.AuthorSigning)
				.Where(x => x != null)
				.ToList();

			if(authorDocflows.Any(x => x.Status == TitleAuthorStatusV5.TitleAuthorStatusInvalidSignature))
			{
				return EdoDocFlowStatus.Error;
			}

			if(authorDocflows.Any(x => x.OperationResult?.WellKnown == WellKnownTitleOperationResult.WellKnownTitleOperationResultRejected)
				|| participantResponses.Any(x => x.Rejection != null))
			{
				return EdoDocFlowStatus.NotAccepted;
			}

			if(participantResponses.Any(x => x.Status == TitleParticipantResponseStatusV5.TitleParticipantResponseStatusWaiting
					|| x.Status == TitleParticipantResponseStatusV5.TitleParticipantResponseStatusVerifying)
				|| authorDocflows.Any(x => x.Status == TitleAuthorStatusV5.TitleAuthorStatusWaiting
					|| x.Status == TitleAuthorStatusV5.TitleAuthorStatusNotReadyToSign
					|| x.Status == TitleAuthorStatusV5.TitleAuthorStatusVerifying))
			{
				return EdoDocFlowStatus.Sent;
			}

			return null;
		}

		private static EdoDocFlowStatus? ResolveResolutionState(ResolutionDocflowV5 resolution)
		{
			if(resolution == null)
			{
				return null;
			}

			switch(resolution.ResolutionStatus)
			{
				case ResolutionStatus.Disapproved:
				case ResolutionStatus.PrimarySignatureRejected:
				case ResolutionStatus.SignatureRequestRejected:
					return EdoDocFlowStatus.NotAccepted;
				case ResolutionStatus.ApprovementRequested:
				case ResolutionStatus.ApprovementSignatureRequested:
				case ResolutionStatus.PrimarySignatureRequested:
				case ResolutionStatus.ActionsRequested:
					return EdoDocFlowStatus.Sent;
				default:
					return null;
			}
		}
	}
}
