using QS.DomainModel.Entity;
using QS.Extensions.Observable.Collections.List;
using System;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo.Bills
{
	/// <summary>
	/// Данные отправленного счета ЭДО
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Neuter,
		NominativePlural = "данные отправленных счетов ЭДО",
		Nominative = "данные отправленного счета ЭДО")]
	public class EdoBillDocument : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private EdoBillDocumentType _type;
		private int _sourceDocumentId;
		private string _number;
		private DateTime _date;
		private decimal _sum;
		private decimal _vatSum;
		private string _author;
		private string _contactPhone;
		private string _deliveryAddress;
		private bool _isSpecial;
		private bool _isWithoutVat;
		private bool _hideDeliveryPoint;
		private string _basis;
		private string _cargoReceiver;
		private string _govContract;
		private EdoBillDocumentSeller _seller;
		private EdoBillDocumentBuyer _buyer;
		private IObservableList<EdoBillDocumentItem> _items = new ObservableList<EdoBillDocumentItem>();

		/// <summary>
		/// Код
		/// </summary>
		[Display(Name = "Код")]
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		/// <summary>
		/// Тип счета
		/// </summary>
		[Display(Name = "Тип счета")]
		public virtual EdoBillDocumentType Type
		{
			get => _type;
			set => SetField(ref _type, value);
		}

		/// <summary>
		/// Код исходного документа
		/// </summary>
		[Display(Name = "Код исходного документа")]
		public virtual int SourceDocumentId
		{
			get => _sourceDocumentId;
			set => SetField(ref _sourceDocumentId, value);
		}

		/// <summary>
		/// Номер счета
		/// </summary>
		[Display(Name = "Номер счета")]
		public virtual string Number
		{
			get => _number;
			set => SetField(ref _number, value);
		}

		/// <summary>
		/// Дата счета
		/// </summary>
		[Display(Name = "Дата счета")]
		public virtual DateTime Date
		{
			get => _date;
			set => SetField(ref _date, value);
		}

		/// <summary>
		/// Сумма
		/// </summary>
		[Display(Name = "Сумма")]
		public virtual decimal Sum
		{
			get => _sum;
			set => SetField(ref _sum, value);
		}

		/// <summary>
		/// Сумма НДС
		/// </summary>
		[Display(Name = "Сумма НДС")]
		public virtual decimal VatSum
		{
			get => _vatSum;
			set => SetField(ref _vatSum, value);
		}

		/// <summary>
		/// Автор
		/// </summary>
		[Display(Name = "Автор")]
		public virtual string Author
		{
			get => _author;
			set => SetField(ref _author, value);
		}

		/// <summary>
		/// Номер для связи
		/// </summary>
		[Display(Name = "Номер для связи")]
		public virtual string ContactPhone
		{
			get => _contactPhone;
			set => SetField(ref _contactPhone, value);
		}

		/// <summary>
		/// Адрес доставки
		/// </summary>
		[Display(Name = "Адрес доставки")]
		public virtual string DeliveryAddress
		{
			get => _deliveryAddress;
			set => SetField(ref _deliveryAddress, value);
		}

		/// <summary>
		/// Особый счет
		/// </summary>
		[Display(Name = "Особый счет")]
		public virtual bool IsSpecial
		{
			get => _isSpecial;
			set => SetField(ref _isSpecial, value);
		}

		/// <summary>
		/// Без НДС
		/// </summary>
		[Display(Name = "Без НДС")]
		public virtual bool IsWithoutVat
		{
			get => _isWithoutVat;
			set => SetField(ref _isWithoutVat, value);
		}

		/// <summary>
		/// Скрыть адрес доставки
		/// </summary>
		[Display(Name = "Скрыть адрес доставки")]
		public virtual bool HideDeliveryPoint
		{
			get => _hideDeliveryPoint;
			set => SetField(ref _hideDeliveryPoint, value);
		}

		/// <summary>
		/// Основание
		/// </summary>
		[Display(Name = "Основание")]
		public virtual string Basis
		{
			get => _basis;
			set => SetField(ref _basis, value);
		}

		/// <summary>
		/// Грузополучатель
		/// </summary>
		[Display(Name = "Грузополучатель")]
		public virtual string CargoReceiver
		{
			get => _cargoReceiver;
			set => SetField(ref _cargoReceiver, value);
		}

		/// <summary>
		/// Идентификатор государственного контракта
		/// </summary>
		[Display(Name = "Идентификатор государственного контракта")]
		public virtual string GovContract
		{
			get => _govContract;
			set => SetField(ref _govContract, value);
		}

		/// <summary>
		/// Продавец
		/// </summary>
		[Display(Name = "Продавец")]
		public virtual EdoBillDocumentSeller Seller
		{
			get => _seller;
			set => SetField(ref _seller, value);
		}

		/// <summary>
		/// Покупатель
		/// </summary>
		[Display(Name = "Покупатель")]
		public virtual EdoBillDocumentBuyer Buyer
		{
			get => _buyer;
			set => SetField(ref _buyer, value);
		}

		/// <summary>
		/// Строки счета
		/// </summary>
		[Display(Name = "Строки счета")]
		public virtual IObservableList<EdoBillDocumentItem> Items
		{
			get => _items;
			set => SetField(ref _items, value);
		}
	}
}
