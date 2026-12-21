using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo.Bills
{
	/// <summary>
	/// Покупатель в данных отправленного счета ЭДО
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "покупатели в данных отправленных счетов ЭДО",
		Nominative = "покупатель в данных отправленного счета ЭДО")]
	public class EdoBillDocumentBuyer : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private string _name;
		private string _address;
		private string _inn;
		private string _kpp;
		private string _contact;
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
		/// Адрес
		/// </summary>
		[Display(Name = "Адрес")]
		public virtual string Address
		{
			get => _address;
			set => SetField(ref _address, value);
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
		/// Контактные телефоны
		/// </summary>
		[Display(Name = "Контактные телефоны")]
		public virtual string Contact
		{
			get => _contact;
			set => SetField(ref _contact, value);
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
