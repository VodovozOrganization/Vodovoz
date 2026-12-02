using TrueMark.Contracts;
using System;
using QS.DomainModel.Entity;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;
using Vodovoz.Core.Domain.Interfaces.TrueMark;
using Vodovoz.Core.Domain.TrueMark;

namespace Vodovoz.Core.Domain.Edo
{
	/// <summary>
	/// Код воды честного знака
	/// </summary>
	[Appellative(
		Gender = GrammaticalGender.Masculine,
		Genitive = "кода честного знака",
		GenitivePlural = "кодов честного знака",
		Nominative = "код честного знака",
		NominativePlural = "код честного знака",
		Accusative = "код честного знака",
		AccusativePlural = "коды честного знака",
		Prepositional = "коде честного знака",
		PrepositionalPlural = "кодах честного знака")]
	public class TrueMarkIdentificationCode : PropertyChangedBase, IDomainObject
	{
		private int _id;
		private int? _parentGroupCodeId;
		private int? _parentTransportCodeId;
		private string _rawCode;
		private bool _isInvalid;
		private string _gtin;
		private string _serialNumber;
		private string _checkCodeKey;
		private string _checkCodeValue;
		private string _cryptoTailKey;
		private string _cryptoTailValue;
		private TrueMarkProductGroup _productGroup;

		[Display(Name = "Код")]
		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		[Display(Name = "Групповой код")]
		public virtual int? ParentGroupCodeId
		{
			get => _parentGroupCodeId;
			set => SetField(ref _parentGroupCodeId, value);
		}

		[Display(Name = "Транспортный код")]
		public virtual int? ParentTransportCodeId
		{
			get => _parentTransportCodeId;
			set => SetField(ref _parentTransportCodeId, value);
		}

		[Display(Name = "Необработанный код")]
		public virtual string RawCode
		{
			get => _rawCode;
			set => SetField(ref _rawCode, value);
		}

		[Display(Name = "Код не валидный")]
		public virtual bool IsInvalid
		{
			get => _isInvalid;
			set => SetField(ref _isInvalid, value);
		}

		[Display(Name = "Код GTIN")]
		public virtual string Gtin
		{
			get => _gtin;
			set => SetField(ref _gtin, value);
		}

		[Display(Name = "Серийный номер экземпляра")]
		public virtual string SerialNumber
		{
			get => _serialNumber;
			set => SetField(ref _serialNumber, value);
		}

		[Display(Name = "Ключ кода проверки")]
		public virtual string CheckCodeKey
		{
			get => _checkCodeKey;
			set => SetField(ref _checkCodeKey, value);
		}

		[Display(Name = "Код проверки")]
		public virtual string CheckCodeValue
		{
			get => _checkCodeValue;
			set => SetField(ref _checkCodeValue, value);
		}

		[Display(Name = "Ключ криптографической части")]
		public virtual string CryptoTailKey
		{
			get => _cryptoTailKey;
			set => SetField(ref _cryptoTailKey, value);
		}

		[Display(Name = "Криптографическая часть")]
		public virtual string CryptoTailValue
		{
			get => _cryptoTailValue;
			set => SetField(ref _cryptoTailValue, value);
		}

		/// <summary>
		/// Товарная группа маркировки (вода / корма для животных)
		/// </summary>
		[Display(Name = "Товарная группа маркировки")]
		public virtual TrueMarkProductGroup ProductGroup
		{
			get => _productGroup;
			set => SetField(ref _productGroup, value);
		}

		public virtual string IdentificationCode => $"01{Gtin}21{SerialNumber}";

		/// <summary>
		/// Получение КИ(кода идентификации) для документа по ЭДО
		/// </summary>
		/// <returns>КИ</returns>
		public virtual string ConvertToIdentificationCode() => GetIdentificationCodeForEdoDocument();
		/// <summary>
		/// Получение КИГУ(кода идентификации групповой упаковки) для документа по ЭДО
		/// </summary>
		/// <returns>КИ</returns>
		public virtual string ConvertToGroupPackagingIdentificationCode() => GetIdentificationCodeForEdoDocument();

		public virtual string CashReceiptCode => TrueMarkCodeHelper.FormatCashReceiptCode(IdentificationCode, CheckCodeKey, CheckCodeValue, CryptoTailKey, CryptoTailValue);


		public override bool Equals(object obj)
		{
			if(obj is TrueMarkIdentificationCode code)
			{
				return RawCode == code.RawCode;
			}
			else
			{
				return false;
			}
		}

		public override int GetHashCode()
		{
			return -1155050507 + EqualityComparer<string>.Default.GetHashCode(RawCode);
		}

		private string GetIdentificationCodeForEdoDocument()
		{
			var code = $"01{Get14CharsGtin()}21{_serialNumber}";
			
			return TryReplaceReservedChars(code);
		}

		private string TryReplaceReservedChars(string code)
		{
			const char lessThan = '<';
			const char greaterThan = '>';
			const char ampersand = '&';
			
			var sb = new StringBuilder(code);
			
			for(var i = 0; i < sb.Length; i++)
			{
				if(sb[i] == lessThan)
				{
					sb.Remove(i, 1);
					sb.Insert(i, "&lt;");
					i += 3;
					continue;
				}
				
				if(sb[i] == greaterThan)
				{
					sb.Remove(i, 1);
					sb.Insert(i, "&gt;");
					i += 3;
					continue;
				}
				
				if(sb[i] == ampersand)
				{
					sb.Remove(i, 1);
					sb.Insert(i, "&amp;");
					i += 4;
				}
			}
			
			return sb.ToString();
		}

		private string Get14CharsGtin()
		{
			var diff = 14 - _gtin.Length;
			var sb = new StringBuilder();
			
			//Если Gtin меньше 14 символов, то дополняем его лидирующими нулями
			for(var i = 0; i < diff; i++)
			{
				sb.Append(0);
			}
			
			sb.Append(_gtin);

			return sb.ToString();
		}

		public virtual string Title => $"Код ЧЗ экземпляра: {Id}, сырой код: {RawCode}";
	}
}
