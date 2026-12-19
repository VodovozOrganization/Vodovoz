using System;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Сопоставляет типы документов ЭДО с параметрами документов Диадока
	/// </summary>
	public static class DiadocDocumentTypeMapper
	{
		/// <summary>
		/// Возвращает параметры типа документа Диадока
		/// </summary>
		public static DiadocDocumentTypeSettings GetSettings(EdoDocumentType documentType)
		{
			switch(documentType)
			{
				case EdoDocumentType.UPD:
					return new DiadocDocumentTypeSettings
					{
						TypeNamedId = "UniversalTransferDocument",
						Function = "СЧФ",
						Version = "utd970_05_03_01"
					};
				case EdoDocumentType.Bill:
					return new DiadocDocumentTypeSettings
					{
						TypeNamedId = "Invoice",
						Function = "Invoice",
						Version = "invoice"
					};
				case EdoDocumentType.InformalOrderDocument:
					return new DiadocDocumentTypeSettings
					{
						TypeNamedId = "Nonformalized",
						Function = "Nonformalized",
						Version = "1"
					};
				default:
					throw new ArgumentOutOfRangeException(nameof(documentType), documentType, null);
			}
		}
	}
}
