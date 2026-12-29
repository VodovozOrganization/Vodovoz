namespace Vodovoz.Core.Application.Payments.PaymentsByToken.Protection
{
	/// <summary>
	/// Настройки защиты сохранённых токенов (секция appsettings "TokenProtection")
	/// </summary>
	public class TokenProtectionOptions
	{
		public const string SectionName = "TokenProtection";

		/// <summary>
		/// Ключ шифрования AES-256, Base64, 32 байта
		/// </summary>
		public string EncryptionKey { get; set; }

		/// <summary>
		/// Ключ HMAC-SHA256, Base64, 32 байта
		/// </summary>
		public string HmacKey { get; set; }
	}
}
