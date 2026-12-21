using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo.Bills
{
	/// <summary>
	/// Продавец в данных отправленного счета ЭДО
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "продавцы в данных отправленных счетов ЭДО",
		Nominative = "продавец в данных отправленного счета ЭДО")]
	public class EdoBillDocumentSeller : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private string _name;
		private string _fullName;
		private string _inn;
		private string _kpp;
		private string _address;
		private string _phone;
		private string _email;
		private string _bankName;
		private string _bankCity;
		private string _bik;
		private string _currentAccount;
		private string _correspondentAccount;
		private string _leaderName;
		private string _accountantName;
		private string _edoAccount;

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
		/// Название
		/// </summary>
		[Display(Name = "Название")]
		public virtual string Name
		{
			get => _name;
			set => SetField(ref _name, value);
		}

		/// <summary>
		/// Полное название
		/// </summary>
		[Display(Name = "Полное название")]
		public virtual string FullName
		{
			get => _fullName;
			set => SetField(ref _fullName, value);
		}

		/// <summary>
		/// ИНН
		/// </summary>
		[Display(Name = "ИНН")]
		public virtual string Inn
		{
			get => _inn;
			set => SetField(ref _inn, value);
		}

		/// <summary>
		/// КПП
		/// </summary>
		[Display(Name = "КПП")]
		public virtual string Kpp
		{
			get => _kpp;
			set => SetField(ref _kpp, value);
		}

		/// <summary>
		/// Юридический адрес
		/// </summary>
		[Display(Name = "Юридический адрес")]
		public virtual string Address
		{
			get => _address;
			set => SetField(ref _address, value);
		}

		/// <summary>
		/// Телефон
		/// </summary>
		[Display(Name = "Телефон")]
		public virtual string Phone
		{
			get => _phone;
			set => SetField(ref _phone, value);
		}

		/// <summary>
		/// Электронная почта
		/// </summary>
		[Display(Name = "Электронная почта")]
		public virtual string Email
		{
			get => _email;
			set => SetField(ref _email, value);
		}

		/// <summary>
		/// Название банка
		/// </summary>
		[Display(Name = "Название банка")]
		public virtual string BankName
		{
			get => _bankName;
			set => SetField(ref _bankName, value);
		}

		/// <summary>
		/// Город банка
		/// </summary>
		[Display(Name = "Город банка")]
		public virtual string BankCity
		{
			get => _bankCity;
			set => SetField(ref _bankCity, value);
		}

		/// <summary>
		/// БИК банка
		/// </summary>
		[Display(Name = "БИК банка")]
		public virtual string Bik
		{
			get => _bik;
			set => SetField(ref _bik, value);
		}

		/// <summary>
		/// Расчетный счет
		/// </summary>
		[Display(Name = "Расчетный счет")]
		public virtual string CurrentAccount
		{
			get => _currentAccount;
			set => SetField(ref _currentAccount, value);
		}

		/// <summary>
		/// Корреспондентский счет
		/// </summary>
		[Display(Name = "Корреспондентский счет")]
		public virtual string CorrespondentAccount
		{
			get => _correspondentAccount;
			set => SetField(ref _correspondentAccount, value);
		}

		/// <summary>
		/// Руководитель
		/// </summary>
		[Display(Name = "Руководитель")]
		public virtual string LeaderName
		{
			get => _leaderName;
			set => SetField(ref _leaderName, value);
		}

		/// <summary>
		/// Бухгалтер
		/// </summary>
		[Display(Name = "Бухгалтер")]
		public virtual string AccountantName
		{
			get => _accountantName;
			set => SetField(ref _accountantName, value);
		}

		/// <summary>
		/// Номер кабинета ЭДО
		/// </summary>
		[Display(Name = "Номер кабинета ЭДО")]
		public virtual string EdoAccount
		{
			get => _edoAccount;
			set => SetField(ref _edoAccount, value);
		}
	}
}
