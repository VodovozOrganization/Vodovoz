using Gamma.Utilities;
using QS.ViewModels;
using System;
using System.Linq;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Orders;

namespace Vodovoz.ViewModels.Edo
{
	public class EdoInOrderDocumentHistoryRowViewModel : ViewModelBase
	{
		private const string _deletedOrderDocumentTitle = "Документ заказа (удалён)";

		public EdoInOrderDocumentHistoryRowViewModel(EdoInOrderDocumentNode documentNode)
		{
			Document = documentNode;

			Time = documentNode.RequestTime;
			TimeString = Time.ToString("dd.MM.yyyy HH:mm");
			Source = documentNode.RequestSource;
			Status = documentNode.TaskStatus;
			StatusString = Status.GetEnumTitle();
			EdoDocumentStatus = documentNode.EdoDocumentStatus;
			DocumentType = MatchDocumentType(documentNode);
			DocumentTypeString = GetDocumentTypeTitle(documentNode);
			SourceString = Source == EdoRequestSource.Manual
				|| (DocumentType == EdoInOrderDocumentType.Bill && !string.IsNullOrWhiteSpace(documentNode.ManualRequestAuthor))
					? documentNode.ManualRequestAuthor
					: Source.GetEnumTitle();
			DocumentGroupType = MatchDocumentsByGroupType(DocumentType);
			DocumentGroupTypeString = DocumentGroupType.GetEnumTitle();
			CodesQuantity = GetCodesQuantity();
			CodesQuantityString = CodesQuantity?.ToString() ?? "-";
			CancellationReason = documentNode.CancellationReason;
		}

		public EdoInOrderDocumentNode Document { get; }

		public virtual EdoInOrderDocumentGroupType DocumentGroupType { get; }
		public virtual string DocumentGroupTypeString { get; }

		public virtual DateTime Time { get; }
		public virtual string TimeString { get; }

		public virtual EdoRequestSource Source { get; }
		public virtual string SourceString { get; }

		public virtual EdoTaskStatus Status { get; }
		public virtual string StatusString { get; }

		public virtual EdoDocumentStatus? EdoDocumentStatus { get; }
		public virtual string EdoDocumentStatusString => EdoDocumentStatus?.GetEnumTitle() ?? string.Empty;

		public virtual EdoInOrderDocumentType DocumentType { get; }
		public virtual string DocumentTypeString { get; }

		public virtual int? CodesQuantity { get; }
		public virtual string CodesQuantityString { get; }

		public virtual string CancellationReason { get; }

		private int? GetCodesQuantity()
		{
			var primaryDocuments = new[]
			{
				EdoInOrderDocumentType.Tender
			};

			if(primaryDocuments.Contains(DocumentType))
			{
				return Document.CodesInRequest;
			}

			return Document.CodesUsedInTask;
		}

		private EdoInOrderDocumentType MatchDocumentType(EdoInOrderDocumentNode document)
		{
			switch(document.TaskType)
			{
				case EdoTaskType.Document:
					return EdoInOrderDocumentType.Upd;
				case EdoTaskType.Receipt:
					return EdoInOrderDocumentType.Receipt;
				case EdoTaskType.InformalOrderDocument:
					return MatchInformalDocuments(document);
				case EdoTaskType.SaveCode:
					return EdoInOrderDocumentType.SaveCode;
				case EdoTaskType.Withdrawal:
					return EdoInOrderDocumentType.Withdrawal;
				case EdoTaskType.Tender:
					return EdoInOrderDocumentType.Tender;
				case EdoTaskType.Transfer:
				case EdoTaskType.BulkAccounting:
					throw new InvalidOperationException($"Задача {document.TaskType} не может использоваться тут");
				default:
					throw new NotSupportedException($"Неизвестный тип задачи: {document.TaskType}.");
			}
		}

		private EdoInOrderDocumentType MatchInformalDocuments(EdoInOrderDocumentNode document)
		{
			switch(document.InformalOrderDocumentType)
			{
				case OrderDocumentType.Bill:
				case OrderDocumentType.SpecialBill:
					return EdoInOrderDocumentType.Bill;
				default:
					return EdoInOrderDocumentType.InformalOrderDocument;
			}
		}

		private string GetDocumentTypeTitle(EdoInOrderDocumentNode document)
		{
			if(DocumentType != EdoInOrderDocumentType.InformalOrderDocument)
			{
				return DocumentType.GetEnumTitle();
			}

			return document.InformalOrderDocumentType?.GetEnumTitle() ?? _deletedOrderDocumentTitle;
		}

		private EdoInOrderDocumentGroupType MatchDocumentsByGroupType(EdoInOrderDocumentType edoInOrderDocumentType)
		{
			switch(edoInOrderDocumentType)
			{
				case EdoInOrderDocumentType.Upd:
				case EdoInOrderDocumentType.Receipt:
				case EdoInOrderDocumentType.Tender:
				case EdoInOrderDocumentType.SaveCode:
					return EdoInOrderDocumentGroupType.Primary;
				case EdoInOrderDocumentType.Bill:
				case EdoInOrderDocumentType.InformalOrderDocument:
					return EdoInOrderDocumentGroupType.Bills;
				case EdoInOrderDocumentType.Withdrawal:
					return EdoInOrderDocumentGroupType.Withdrawal;
				default:
					throw new NotSupportedException($"Не поддерживается отправка документа: {edoInOrderDocumentType}.");
			}
		}
	}
}
