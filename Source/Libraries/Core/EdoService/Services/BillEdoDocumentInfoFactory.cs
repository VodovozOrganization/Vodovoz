using TaxcomEdo.Contracts.Documents;
using Vodovoz.Core.Domain.Edo;

namespace EdoService.Library.Services
{
	/// <summary>
	/// Формирует DTO счета для отправки через ЭДО провайдера
	/// </summary>
	public interface IBillEdoDocumentInfoFactory
	{
		/// <summary>
		/// Создает информацию для отправки счета
		/// </summary>
		InfoForCreatingEdoInformalOrderDocument Create(BillEdoDocument billDocument, byte[] pdf);
	}

	/// <inheritdoc />
	public class BillEdoDocumentInfoFactory : IBillEdoDocumentInfoFactory
	{
		public InfoForCreatingEdoInformalOrderDocument Create(BillEdoDocument billDocument, byte[] pdf)
		{
			return new InfoForCreatingEdoInformalOrderDocument
			{
				MainDocumentId = billDocument.FileId,
				IsBill = true,
				Sum = billDocument.Sum,
				OrganizationInfoForEdo = new EdoParticipantInfo
				{
					Inn = billDocument.OrganizationInn,
					Kpp = billDocument.OrganizationKpp,
					OrganizationFullName = billDocument.OrganizationFullName,
					TaxcomEdoAccountId = billDocument.OrganizationTaxcomEdoAccountId
				},
				CounterpartyInfoForEdo = new EdoParticipantInfo
				{
					Inn = billDocument.CounterpartyInn,
					Kpp = billDocument.CounterpartyKpp,
					OrganizationFullName = billDocument.CounterpartyFullName,
					TaxcomEdoAccountId = billDocument.CounterpartyTaxcomEdoAccountId
				},
				FileData = new OrderDocumentFileData
				{
					OrderId = billDocument.OrderId ?? 0,
					BillNumber = billDocument.BillNumber,
					FileName = billDocument.FileName,
					DocumentDate = billDocument.DocumentDate,
					Image = pdf
				}
			};
		}
	}
}
