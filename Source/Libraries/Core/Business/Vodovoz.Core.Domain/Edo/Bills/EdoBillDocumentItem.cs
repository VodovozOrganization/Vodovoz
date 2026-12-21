using QS.DomainModel.Entity;
using System.ComponentModel.DataAnnotations;

namespace Vodovoz.Core.Domain.Edo.Bills
{
	/// <summary>
	/// Строка данных отправленного счета ЭДО
	/// </summary>
	[Appellative(Gender = GrammaticalGender.Feminine,
		NominativePlural = "строки данных отправленных счетов ЭДО",
		Nominative = "строка данных отправленного счета ЭДО")]
	public class EdoBillDocumentItem : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private string _name;
		private int? _nomenclatureId;
		private string _unitName;
		private decimal _count;
		private decimal _price;
		private decimal? _vatRate;
		private decimal _vatSum;
		private decimal _discountPercent;
		private decimal _discountSum;
		private decimal _sum;
		private EdoBillDocument _billDocument;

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
		/// Наименование
		/// </summary>
		[Display(Name = "Наименование")]
		public virtual string Name
		{
			get => _name;
			set => SetField(ref _name, value);
		}

		/// <summary>
		/// Код номенклатуры
		/// </summary>
		[Display(Name = "Код номенклатуры")]
		public virtual int? NomenclatureId
		{
			get => _nomenclatureId;
			set => SetField(ref _nomenclatureId, value);
		}

		/// <summary>
		/// Единица измерения
		/// </summary>
		[Display(Name = "Единица измерения")]
		public virtual string UnitName
		{
			get => _unitName;
			set => SetField(ref _unitName, value);
		}

		/// <summary>
		/// Количество
		/// </summary>
		[Display(Name = "Количество")]
		public virtual decimal Count
		{
			get => _count;
			set => SetField(ref _count, value);
		}

		/// <summary>
		/// Цена
		/// </summary>
		[Display(Name = "Цена")]
		public virtual decimal Price
		{
			get => _price;
			set => SetField(ref _price, value);
		}

		/// <summary>
		/// Ставка НДС, null - без НДС
		/// </summary>
		[Display(Name = "Ставка НДС")]
		public virtual decimal? VatRate
		{
			get => _vatRate;
			set => SetField(ref _vatRate, value);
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
		/// Скидка в процентах
		/// </summary>
		[Display(Name = "Скидка в процентах")]
		public virtual decimal DiscountPercent
		{
			get => _discountPercent;
			set => SetField(ref _discountPercent, value);
		}

		/// <summary>
		/// Скидка в рублях
		/// </summary>
		[Display(Name = "Скидка в рублях")]
		public virtual decimal DiscountSum
		{
			get => _discountSum;
			set => SetField(ref _discountSum, value);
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
		/// Данные отправленного счета
		/// </summary>
		[Display(Name = "Данные отправленного счета")]
		public virtual EdoBillDocument BillDocument
		{
			get => _billDocument;
			set => SetField(ref _billDocument, value);
		}
	}
}
