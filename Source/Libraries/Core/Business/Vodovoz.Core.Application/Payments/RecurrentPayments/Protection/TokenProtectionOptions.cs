namespace Vodovoz.Core.Application.Payments.RecurrentPayments.Protection
{
	/// <summary>
	/// Настройки защиты токенов рекуррентных платежей (секция appsettings "TokenProtection")
	/// </summary>
	public class TokenProtectionOptions
	{
		public const string SectionName = "TokenProtection";

		/// <summary>
		/// Включена ли защита токенов. Если false - токены сохраняются как есть (для отката)
		/// </summary>
		public bool Enabled { get; set; } = true;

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
