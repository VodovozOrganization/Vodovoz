using System.Collections.Generic;
using Diadoc.Api.Proto;
using Diadoc.Api.Proto.Docflow;
using Edo.Diadoc.Worker.Services;
using NUnit.Framework;
using Vodovoz.Core.Domain.Documents;
using DResolutionStatus = Diadoc.Api.Proto.Docflow.ResolutionStatus;
using RevocationStatus = Diadoc.Api.Proto.Documents.RevocationStatus;

namespace DiadocApi.Sdk.Tests
{
	[TestFixture]
	public class DiadocDocflowStatusResolverTests
	{
		[Test]
		public void Resolve_RevocationAccepted_ReturnsCancelled()
		{
			var docflow = CreateDocflow("Success");
			docflow.Revocation = new RevocationDocflowV5
			{
				RevocationStatus = RevocationStatus.RevocationAccepted
			};

			Assert.That(DiadocDocflowStatusResolver.Resolve(docflow, "Success"), Is.EqualTo(EdoDocFlowStatus.Cancelled));
		}

		[Test]
		public void Resolve_RevocationRequested_ReturnsWaitingForCancellation()
		{
			var docflow = CreateDocflow("Warning");
			docflow.Revocation = new RevocationDocflowV5
			{
				RevocationStatus = RevocationStatus.RevocationIsRequestedByMe
			};

			Assert.That(DiadocDocflowStatusResolver.Resolve(docflow, "Warning"), Is.EqualTo(EdoDocFlowStatus.WaitingForCancellation));
		}

		[Test]
		public void Resolve_SignatureRejected_ReturnsNotAccepted()
		{
			var docflow = CreateDocflow("Warning");
			docflow.Titles.Add(new TitleDocflow
			{
				AuthorSigning = new TitleAuthorDocflow { Status = TitleAuthorStatusV5.TitleAuthorStatusSigned },
				ParticipantDocflows =
				{
					new TitleParticipantDocflow
					{
						Response = new TitleParticipantResponseDocflow
						{
							Status = TitleParticipantResponseStatusV5.TitleParticipantResponseStatusSignatureRejected
						}
					}
				}
			});

			Assert.That(DiadocDocflowStatusResolver.Resolve(docflow, "Warning"), Is.EqualTo(EdoDocFlowStatus.NotAccepted));
		}

		[Test]
		public void Resolve_InvalidSignature_ReturnsError()
		{
			var docflow = CreateDocflow("Warning");
			docflow.Titles.Add(new TitleDocflow
			{
				AuthorSigning = new TitleAuthorDocflow { Status = TitleAuthorStatusV5.TitleAuthorStatusSigned },
				ParticipantDocflows =
				{
					new TitleParticipantDocflow
					{
						Response = new TitleParticipantResponseDocflow
						{
							Status = TitleParticipantResponseStatusV5.TitleParticipantResponseStatusInvalidSignature
						}
					}
				}
			});

			Assert.That(DiadocDocflowStatusResolver.Resolve(docflow, "Warning"), Is.EqualTo(EdoDocFlowStatus.Error));
		}

		[Test]
		public void Resolve_ResolutionDisapproved_ReturnsNotAccepted()
		{
			var docflow = CreateDocflow("Success");
			docflow.Resolution = new ResolutionDocflowV5
			{
				ResolutionStatus = DResolutionStatus.Disapproved
			};

			Assert.That(DiadocDocflowStatusResolver.Resolve(docflow, "Success"), Is.EqualTo(EdoDocFlowStatus.NotAccepted));
		}

		[Test]
		public void Resolve_AmendmentRequested_ReturnsAmendmentRequested()
		{
			var docflow = CreateDocflow("Success");
			docflow.AmendmentRequests.Add(new AmendmentRequestDocflowV5 { AmendmentFlags = 1 });

			Assert.That(DiadocDocflowStatusResolver.Resolve(docflow, "Success"), Is.EqualTo(EdoDocFlowStatus.AmendmentRequested));
		}

		[TestCase("Success", EdoDocFlowStatus.Succeed)]
		[TestCase("Warning", EdoDocFlowStatus.WaitingForSignature)]
		[TestCase("Error", EdoDocFlowStatus.Error)]
		[TestCase("Info", EdoDocFlowStatus.InProgress)]
		public void Resolve_FallsBackToSeverity(string severity, EdoDocFlowStatus expected)
		{
			Assert.That(DiadocDocflowStatusResolver.Resolve(CreateDocflow(severity), severity), Is.EqualTo(expected));
			Assert.That(DiadocDocflowStatusResolver.Resolve(null, severity), Is.EqualTo(expected));
		}

		private static DocflowV5 CreateDocflow(string severity)
		{
			return new DocflowV5
			{
				DocflowStatus = new DocflowStatusV3
				{
					PrimaryStatus = new DocflowStatusModelV3 { Severity = severity }
				}
			};
		}
	}
}
