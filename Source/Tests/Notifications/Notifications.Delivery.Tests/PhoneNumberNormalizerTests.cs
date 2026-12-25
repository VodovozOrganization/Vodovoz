using Vodovoz.Services.Notifications;
using Xunit;

namespace Notifications.Delivery.Tests
{
	public class PhoneNumberNormalizerTests
	{
		[Theory]
		[InlineData("+79991234567", "9991234567")]
		[InlineData("89991234567", "9991234567")]
		[InlineData("9991234567", "9991234567")]
		[InlineData("+7 (999) 123-45-67", "9991234567")]
		public void Normalize_ValidPhone_ReturnsTenDigits(string phone, string expected)
		{
			Assert.Equal(expected, PhoneNumberNormalizer.Normalize(phone));
		}

		[Theory]
		[InlineData(null)]
		[InlineData("")]
		[InlineData("   ")]
		[InlineData("123-45")]
		[InlineData("+1 202 555 0143")]
		public void Normalize_InvalidPhone_ReturnsNull(string phone)
		{
			Assert.Null(PhoneNumberNormalizer.Normalize(phone));
		}
	}
}
