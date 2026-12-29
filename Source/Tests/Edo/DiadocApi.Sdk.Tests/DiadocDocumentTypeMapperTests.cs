using Edo.Diadoc.Worker.Services;
using NUnit.Framework;
using Vodovoz.Core.Domain.Edo;

namespace DiadocApi.Sdk.Tests
{
	[TestFixture]
	public class DiadocDocumentTypeMapperTests
	{
		[TestCase(EdoDocumentType.UPD, "UniversalTransferDocument", "СЧФ", "utd970_05_03_01")]
		[TestCase(EdoDocumentType.Bill, "Invoice", "Invoice", "invoice")]
		[TestCase(EdoDocumentType.InformalOrderDocument, "Nonformalized", "Nonformalized", "1")]
		public void GetSettings_MapsDocumentType(
			EdoDocumentType documentType,
			string typeNamedId,
			string function,
			string version)
		{
			var settings = DiadocDocumentTypeMapper.GetSettings(documentType);

			Assert.That(settings.TypeNamedId, Is.EqualTo(typeNamedId));
			Assert.That(settings.Function, Is.EqualTo(function));
			Assert.That(settings.Version, Is.EqualTo(version));
		}
	}
}
