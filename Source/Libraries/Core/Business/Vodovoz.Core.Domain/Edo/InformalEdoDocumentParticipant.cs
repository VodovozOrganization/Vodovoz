using System.ComponentModel.DataAnnotations;
using QS.DomainModel.Entity;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Участник отправки неформализованного документа ЭДО
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Masculine,
		NominativePlural = "участники отправки неформализованных документов ЭДО",
		Nominative = "участник отправки неформализованного документа ЭДО")]
	public class InformalEdoDocumentParticipant : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private string _inn;
		private string _kpp;
		private string _fullName;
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
		/// Полное название
		/// </summary>
		[Display(Name = "Полное название")]
		public virtual string FullName
		{
			get => _fullName;
			set => SetField(ref _fullName, value);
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
