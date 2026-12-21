using System;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Исходящий неформализованный ЭДО документ 
	/// </summary>
	public class OutgoingInformalEdoDocument : OutgoingEdoDocument
	{
		private int _informalDocumentTaskId;
		private string _pdfFileKey;
		private Guid? _mainDocumentId;
		private string _fileName;
		private string _documentNumber;
		private DateTime? _documentDate;
		private decimal? _documentSum;
		private InformalEdoDocumentParticipant _sender;
		private InformalEdoDocumentParticipant _receiver;

		/// <summary>
		/// Идентификатор задачи исходящего неформализованного документа
		/// </summary>
		[Display(Name = "Идентификатор задачи")]
		public virtual int InformalDocumentTaskId
		{
			get => _informalDocumentTaskId;
			set => SetField(ref _informalDocumentTaskId, value);
		}

		/// <summary>
		/// Ключ PDF документа в хранилище
		/// </summary>
		[Display(Name = "Ключ PDF документа")]
		public virtual string PdfFileKey
		{
			get => _pdfFileKey;
			set => SetField(ref _pdfFileKey, value);
		}

		/// <summary>
		/// Внешний идентификатор документа у оператора ЭДО
		/// </summary>
		[Display(Name = "Внешний идентификатор документа")]
		public virtual Guid? MainDocumentId
		{
			get => _mainDocumentId;
			set => SetField(ref _mainDocumentId, value);
		}

		/// <summary>
		/// Имя файла документа
		/// </summary>
		[Display(Name = "Имя файла")]
		public virtual string FileName
		{
			get => _fileName;
			set => SetField(ref _fileName, value);
		}

		/// <summary>
		/// Номер документа
		/// </summary>
		[Display(Name = "Номер документа")]
		public virtual string DocumentNumber
		{
			get => _documentNumber;
			set => SetField(ref _documentNumber, value);
		}

		/// <summary>
		/// Дата документа
		/// </summary>
		[Display(Name = "Дата документа")]
		public virtual DateTime? DocumentDate
		{
			get => _documentDate;
			set => SetField(ref _documentDate, value);
		}

		/// <summary>
		/// Сумма документа
		/// </summary>
		[Display(Name = "Сумма документа")]
		public virtual decimal? DocumentSum
		{
			get => _documentSum;
			set => SetField(ref _documentSum, value);
		}

		/// <summary>
		/// Отправитель документа
		/// </summary>
		[Display(Name = "Отправитель")]
		public virtual InformalEdoDocumentParticipant Sender
		{
			get => _sender;
			set => SetField(ref _sender, value);
		}

		/// <summary>
		/// Получатель документа
		/// </summary>
		[Display(Name = "Получатель")]
		public virtual InformalEdoDocumentParticipant Receiver
		{
			get => _receiver;
			set => SetField(ref _receiver, value);
		}
	}
}
