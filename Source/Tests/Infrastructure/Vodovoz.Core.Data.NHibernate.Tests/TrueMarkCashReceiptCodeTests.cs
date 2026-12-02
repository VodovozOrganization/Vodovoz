using System;
using TrueMark.Contracts;
using Vodovoz.Core.Domain.TrueMark;
using Xunit;

namespace Vodovoz.Core.Data.NHibernate.Tests
{
	/// <summary>
	/// Проверки сборки кода маркировки для фискального чека после разделения
	/// кода проверки на составные части. Результат должен совпадать с прежним форматом.
	/// </summary>
	public class TrueMarkCashReceiptCodeTests
	{
		private const string _gs = "\u001d";
		private const string _waterIdentificationCode = "0104602009723186215qE+ixJ6tm9C=";
		private const string _waterCheckCodeValue = "5Er5";

		private const string _petIdentificationCode = "0104640201670976215=2t)P";
		private const string _petCheckCodeValue = "EE12";
		private const string _petCryptoTailValue = "tqOjrXwoAjqpUM3Kd3mjT25MsI6nsgTCXYHDekaIEDo=";

		[Fact]
		public void Water_CodeWithAi93_FormatsAsBefore()
		{
			var result = TrueMarkCodeHelper.FormatCashReceiptCode(
				_waterIdentificationCode,
				"93",
				_waterCheckCodeValue,
				null,
				null);

			Assert.Equal($"{_waterIdentificationCode}{_gs}93{_waterCheckCodeValue}", result);
		}

		[Fact]
		public void PetFood_ShortStructure_FormatsAsBefore()
		{
			var result = TrueMarkCodeHelper.FormatCashReceiptCode(
				_petIdentificationCode,
				"93",
				"Ujpf",
				null,
				null);

			Assert.Equal($"{_petIdentificationCode}{_gs}93Ujpf", result);
		}

		[Fact]
		public void PetFood_LongStructure_FormatsAsBefore()
		{
			var result = TrueMarkCodeHelper.FormatCashReceiptCode(
				_petIdentificationCode,
				"91",
				_petCheckCodeValue,
				"92",
				_petCryptoTailValue);

			Assert.Equal(
				$"{_petIdentificationCode}{_gs}91{_petCheckCodeValue}{_gs}92{_petCryptoTailValue}",
				result);
		}

		[Fact]
		public void NoCheckCode_ReturnsIdentificationCode()
		{
			Assert.Equal(
				_waterIdentificationCode,
				TrueMarkCodeHelper.FormatCashReceiptCode(_waterIdentificationCode, null, null, null, null));

			Assert.Equal(
				_waterIdentificationCode,
				TrueMarkCodeHelper.FormatCashReceiptCode(_waterIdentificationCode, "93", null, null, null));
		}

		[Fact]
		public void CryptoTailWithoutKey_IsIgnored()
		{
			var result = TrueMarkCodeHelper.FormatCashReceiptCode(
				_petIdentificationCode,
				"91",
				_petCheckCodeValue,
				null,
				_petCryptoTailValue);

			Assert.Equal($"{_petIdentificationCode}{_gs}91{_petCheckCodeValue}", result);
		}
	}
}
