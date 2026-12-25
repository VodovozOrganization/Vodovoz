using Edo.Diadoc.Worker.Services;
using NUnit.Framework;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;

namespace DiadocApi.Sdk.Tests
{
	[TestFixture]
	public class DiadocDocflowStatusMapperTests
	{
		[TestCase("Success", EdoDocFlowStatus.Succeed)]
		[TestCase("Warning", EdoDocFlowStatus.WaitingForSignature)]
		[TestCase("Error", EdoDocFlowStatus.Error)]
		[TestCase("Info", EdoDocFlowStatus.InProgress)]
		[TestCase(null, EdoDocFlowStatus.InProgress)]
		public void MapStatus_MapsSeverity(string severity, EdoDocFlowStatus expected)
		{
			Assert.That(DiadocDocflowStatusMapper.MapStatus(severity), Is.EqualTo(expected));
		}

		[TestCase("RevocationAccepted", EdoDocFlowStatus.Cancelled)]
		[TestCase("RevocationIsRequestedByMe", EdoDocFlowStatus.WaitingForCancellation)]
		[TestCase("RequestsMyRevocation", EdoDocFlowStatus.WaitingForCancellation)]
		[TestCase("RevocationRejected", null)]
		[TestCase("RevocationStatusNone", null)]
		public void MapRevocationStatus_MapsRevocation(string revocationStatus, EdoDocFlowStatus? expected)
		{
			Assert.That(DiadocDocflowStatusMapper.MapRevocationStatus(revocationStatus), Is.EqualTo(expected));
		}

		[TestCase("SuccessProcessed", TrueMarkTraceabilityStatus.Accepted)]
		[TestCase("SuccessProcessedFixation", TrueMarkTraceabilityStatus.Accepted)]
		[TestCase("ProcessingError", TrueMarkTraceabilityStatus.Rejected)]
		[TestCase("ProcessingErrorFixation", TrueMarkTraceabilityStatus.Rejected)]
		[TestCase("SuccessProcessedFixationCancel", TrueMarkTraceabilityStatus.CancellationAccepted)]
		[TestCase("ProcessingErrorFixationCancel", TrueMarkTraceabilityStatus.CancellationRejected)]
		[TestCase("InProcessing", null)]
		[TestCase("GisReceivingError", null)]
		public void MapTrueMarkStatus_MapsGisStatus(string namedId, TrueMarkTraceabilityStatus? expected)
		{
			Assert.That(DiadocDocflowStatusMapper.MapTrueMarkStatus(namedId), Is.EqualTo(expected));
		}

		[TestCase(EdoDocFlowStatus.Succeed, EdoDocumentStatus.Succeed)]
		[TestCase(EdoDocFlowStatus.Sent, EdoDocumentStatus.Sent)]
		[TestCase(EdoDocFlowStatus.Warning, EdoDocumentStatus.Warning)]
		[TestCase(EdoDocFlowStatus.Error, EdoDocumentStatus.Error)]
		[TestCase(EdoDocFlowStatus.Cancelled, EdoDocumentStatus.Cancelled)]
		[TestCase(EdoDocFlowStatus.WaitingForCancellation, EdoDocumentStatus.WaitingForCancellation)]
		[TestCase(EdoDocFlowStatus.NotAccepted, EdoDocumentStatus.NotAccepted)]
		[TestCase(EdoDocFlowStatus.CompletedWithDivergences, EdoDocumentStatus.CompletedWithDivergences)]
		[TestCase(EdoDocFlowStatus.AmendmentRequested, EdoDocumentStatus.AmendmentRequested)]
		[TestCase(EdoDocFlowStatus.WaitingForSignature, EdoDocumentStatus.WaitingForSignature)]
		[TestCase(EdoDocFlowStatus.NotStarted, EdoDocumentStatus.NotStarted)]
		[TestCase(EdoDocFlowStatus.InProgress, EdoDocumentStatus.InProgress)]
		public void MapEdoDocumentStatus_MapsState(EdoDocFlowStatus state, EdoDocumentStatus expected)
		{
			Assert.That(DiadocDocflowStatusMapper.MapEdoDocumentStatus(state), Is.EqualTo(expected));
		}
	}
}
