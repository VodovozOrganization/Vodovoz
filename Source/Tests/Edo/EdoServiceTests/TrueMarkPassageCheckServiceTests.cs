using System;
using System.Linq;
using Edo.Admin.Aggregation;
using NSubstitute;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Settings.Edo;
using Xunit;

namespace EdoServices.Tests
{
	public class TrueMarkPassageCheckServiceTests
	{
		private static readonly DateTime _storageStartDate = new DateTime(2026, 10, 22);
		private static readonly DateTime _beforeStorageStart = _storageStartDate.AddDays(-1);
		private static readonly DateTime _afterStorageStart = _storageStartDate.AddDays(1);

		private readonly TrueMarkPassageCheckService _service;

		public TrueMarkPassageCheckServiceTests()
		{
			var edoSettings = Substitute.For<IEdoSettings>();
			edoSettings.TrueMarkTraceabilityStatusStorageStartDate.Returns(_storageStartDate);

			_service = new TrueMarkPassageCheckService(edoSettings);
		}

		[Fact]
		public void NoSigns_CodesNotPassed()
		{
			var signs = Signs(Document(docflows: Docflow(_afterStorageStart)));

			AssertResult(signs, codesPassed: false, TrueMarkPassageCheckBasis.NoSigns);
		}

		[Fact]
		public void NoDocuments_CodesNotPassed()
		{
			AssertResult(Signs(), codesPassed: false, TrueMarkPassageCheckBasis.NoSigns);
		}

		[Fact]
		public void DocumentWithoutDocflows_CodesNotPassed()
		{
			AssertResult(Signs(Document()), codesPassed: false, TrueMarkPassageCheckBasis.NoSigns);
		}

		[Fact]
		public void SuccessfulWithdrawal_CodesPassed()
		{
			var signs = Signs(Document(docflows: Docflow(_afterStorageStart)));
			signs.HasSuccessfulWithdrawal = true;

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.SuccessfulWithdrawal);
		}

		[Fact]
		public void R3_5b_RejectedByTrueMarkWithSuccessfulWithdrawal_CodesPassed()
		{
			var signs = Signs(Document(docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)));
			signs.HasSuccessfulWithdrawal = true;

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.SuccessfulWithdrawal);
		}

		[Theory]
		[InlineData(TrueMarkTraceabilityStatus.Accepted)]
		[InlineData(TrueMarkTraceabilityStatus.CancellationAccepted)]
		[InlineData(TrueMarkTraceabilityStatus.CancellationRejected)]
		public void PositiveTraceabilityStatus_CodesPassed(TrueMarkTraceabilityStatus status)
		{
			var signs = Signs(Document(docflows: Docflow(_afterStorageStart, status)));

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.PositiveTraceabilityStatus);
		}

		[Fact]
		public void PositiveTraceabilityStatusInSecondDocflow_CodesPassed()
		{
			var signs = Signs(Document(docflows: new[]
			{
				Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected),
				Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Accepted)
			}));

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.PositiveTraceabilityStatus);
		}

		[Fact]
		public void R3_5_RejectedByTrueMark_CodesNotPassed()
		{
			var signs = Signs(Document(docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)));

			AssertResult(signs, codesPassed: false, TrueMarkPassageCheckBasis.TraceabilityStatusRejected);
		}

		[Fact]
		public void R3_5a_RejectedByTrueMarkButAcceptedByClient_CodesNotPassed()
		{
			var signs = Signs(Document(
				acceptTime: _afterStorageStart,
				docflows: Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)));

			AssertResult(signs, codesPassed: false, TrueMarkPassageCheckBasis.TraceabilityStatusRejected);
		}

		[Fact]
		public void RejectedByTrueMarkAndOtherDocflowCreatedBeforeStorageWithoutStatus_CodesNotPassed()
		{
			var signs = Signs(Document(docflows: new[]
			{
				Docflow(_beforeStorageStart),
				Docflow(_afterStorageStart, TrueMarkTraceabilityStatus.Rejected)
			}));

			AssertResult(signs, codesPassed: false, TrueMarkPassageCheckBasis.TraceabilityStatusRejected);
		}

		[Fact]
		public void R3_10b_AcceptTimeWithoutTraceabilityStatus_CodesPassed()
		{
			var signs = Signs(Document(acceptTime: _afterStorageStart, docflows: Docflow(_afterStorageStart)));

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.AcceptedByClient);
		}

		[Fact]
		public void AcceptTimeInSecondDocument_CodesPassed()
		{
			var signs = Signs(
				Document(docflows: Docflow(_afterStorageStart)),
				Document(acceptTime: _afterStorageStart, docflows: Docflow(_afterStorageStart)));

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.AcceptedByClient);
		}

		[Fact]
		public void DocflowCreatedBeforeStorageWithoutStatus_CodesPassed()
		{
			var signs = Signs(Document(docflows: Docflow(_beforeStorageStart)));

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.CreatedBeforeTraceabilityStatusStorage);
		}

		[Fact]
		public void DocflowCreatedBeforeStorageAmongNewDocflows_CodesPassed()
		{
			var signs = Signs(
				Document(docflows: Docflow(_afterStorageStart)),
				Document(docflows: Docflow(_beforeStorageStart)));

			AssertResult(signs, codesPassed: true, TrueMarkPassageCheckBasis.CreatedBeforeTraceabilityStatusStorage);
		}

		[Fact]
		public void DocflowCreatedAtStorageStart_IsNotSign()
		{
			var signs = Signs(Document(docflows: Docflow(_storageStartDate)));

			AssertResult(signs, codesPassed: false, TrueMarkPassageCheckBasis.NoSigns);
		}

		private void AssertResult(OrderTaskCancellationSignsNode signs, bool codesPassed, TrueMarkPassageCheckBasis basis)
		{
			var result = _service.Check(signs);

			Assert.Equal(codesPassed, result.CodesPassed);
			Assert.Equal(basis, result.Basis);
		}

		private static OrderTaskCancellationSignsNode Signs(params EdoDocumentSignNode[] documents) =>
			new OrderTaskCancellationSignsNode { Documents = documents.ToList() };

		private static EdoDocumentSignNode Document(DateTime? acceptTime = null, params DocflowSignNode[] docflows) =>
			new EdoDocumentSignNode
			{
				AcceptTime = acceptTime,
				Docflows = docflows.ToList()
			};

		private static DocflowSignNode Docflow(DateTime creationTime, TrueMarkTraceabilityStatus? traceabilityStatus = null) =>
			new DocflowSignNode
			{
				CreationTime = creationTime,
				TrueMarkTraceabilityStatus = traceabilityStatus
			};
	}
}
