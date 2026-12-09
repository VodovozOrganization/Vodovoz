using QS.DomainModel.Entity;
using System;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// ЭДО документ счета: сохраняет все данные, которые отправляются в ЭДО провайдер.
	/// Заменяет снимок счета (document_snapshot), который раньше хранился в заявке.
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		Nominative = "ЭДО документ счета",
		NominativePlural = "ЭДО документы счетов"
	)]
	public class BillEdoDocument : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private DateTime _creationTime;
		private int _orderDocumentTaskId;
		private int? _outgoingDocumentId;
		private int _sourceDocumentId;
		private int? _orderId;
		private Guid _fileId;
		private string _billNumber;
		private DateTime _documentDate;
		private decimal _sum;
		private string _fileName;
		private string _organizationInn;
		private string _organizationKpp;
		private string _organizationFullName;
		private string _organizationTaxcomEdoAccountId;
		private string _counterpartyInn;
		private string _counterpartyKpp;
		private string _counterpartyFullName;
		private string _counterpartyTaxcomEdoAccountId;

		[Display(Name = "Код")]
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		[Display(Name = "Дата создания")]
		public virtual DateTime CreationTime
		{
			get => _creationTime;
			set => SetField(ref _creationTime, value);
		}

		/// <summary>
		/// Идентификатор ЭДО задачи, в рамках которой сформирован документ
		/// </summary>
		[Display(Name = "Задача ЭДО")]
		public virtual int OrderDocumentTaskId
		{
			get => _orderDocumentTaskId;
			set => SetField(ref _orderDocumentTaskId, value);
		}

		/// <summary>
		/// Идентификатор исходящего ЭДО документа
		/// </summary>
		[Display(Name = "Исходящий ЭДО документ")]
		public virtual int? OutgoingDocumentId
		{
			get => _outgoingDocumentId;
			set => SetField(ref _outgoingDocumentId, value);
		}

		/// <summary>
		/// Идентификатор исходного документа счета
		/// </summary>
		[Display(Name = "Исходный документ")]
		public virtual int SourceDocumentId
		{
			get => _sourceDocumentId;
			set => SetField(ref _sourceDocumentId, value);
		}

		/// <summary>
		/// Идентификатор заказа, если счет относится к заказу
		/// </summary>
		[Display(Name = "Заказ")]
		public virtual int? OrderId
		{
			get => _orderId;
			set => SetField(ref _orderId, value);
		}

		/// <summary>
		/// Идентификатор PDF файла счета в файловом хранилище
		/// </summary>
		[Display(Name = "Файл")]
		public virtual Guid FileId
		{
			get => _fileId;
			set => SetField(ref _fileId, value);
		}

		/// <summary>
		/// Номер счета
		/// </summary>
		[Display(Name = "Номер счета")]
		public virtual string BillNumber
		{
			get => _billNumber;
			set => SetField(ref _billNumber, value);
		}

		/// <summary>
		/// Дата счета
		/// </summary>
		[Display(Name = "Дата счета")]
		public virtual DateTime DocumentDate
		{
			get => _documentDate;
			set => SetField(ref _documentDate, value);
		}

		/// <summary>
		/// Сумма счета
		/// </summary>
		[Display(Name = "Сумма")]
		public virtual decimal Sum
		{
			get => _sum;
			set => SetField(ref _sum, value);
		}

		/// <summary>
		/// Имя PDF файла счета
		/// </summary>
		[Display(Name = "Имя файла")]
		public virtual string FileName
		{
			get => _fileName;
			set => SetField(ref _fileName, value);
		}

		/// <summary>
		/// ИНН организации-отправителя
		/// </summary>
		[Display(Name = "ИНН организации")]
		public virtual string OrganizationInn
		{
			get => _organizationInn;
			set => SetField(ref _organizationInn, value);
		}

		/// <summary>
		/// КПП организации-отправителя
		/// </summary>
		[Display(Name = "КПП организации")]
		public virtual string OrganizationKpp
		{
			get => _organizationKpp;
			set => SetField(ref _organizationKpp, value);
		}

		/// <summary>
		/// Наименование организации-отправителя
		/// </summary>
		[Display(Name = "Наименование организации")]
		public virtual string OrganizationFullName
		{
			get => _organizationFullName;
			set => SetField(ref _organizationFullName, value);
		}

		/// <summary>
		/// Идентификатор ЭДО кабинета организации-отправителя
		/// </summary>
		[Display(Name = "ЭДО кабинет организации")]
		public virtual string OrganizationTaxcomEdoAccountId
		{
			get => _organizationTaxcomEdoAccountId;
			set => SetField(ref _organizationTaxcomEdoAccountId, value);
		}

		/// <summary>
		/// ИНН контрагента-получателя
		/// </summary>
		[Display(Name = "ИНН контрагента")]
		public virtual string CounterpartyInn
		{
			get => _counterpartyInn;
			set => SetField(ref _counterpartyInn, value);
		}

		/// <summary>
		/// КПП контрагента-получателя
		/// </summary>
		[Display(Name = "КПП контрагента")]
		public virtual string CounterpartyKpp
		{
			get => _counterpartyKpp;
			set => SetField(ref _counterpartyKpp, value);
		}

		/// <summary>
		/// Наименование контрагента-получателя
		/// </summary>
		[Display(Name = "Наименование контрагента")]
		public virtual string CounterpartyFullName
		{
			get => _counterpartyFullName;
			set => SetField(ref _counterpartyFullName, value);
		}

		/// <summary>
		/// Идентификатор ЭДО кабинета контрагента-получателя
		/// </summary>
		[Display(Name = "ЭДО кабинет контрагента")]
		public virtual string CounterpartyTaxcomEdoAccountId
		{
			get => _counterpartyTaxcomEdoAccountId;
			set => SetField(ref _counterpartyTaxcomEdoAccountId, value);
		}
	}
}
