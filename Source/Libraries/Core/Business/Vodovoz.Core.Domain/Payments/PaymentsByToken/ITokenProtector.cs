namespace Vodovoz.Core.Domain.Payments.PaymentsByToken
{
	/// <summary>
	/// Шифрует и расшифровывает токены платежей
	/// </summary>
	public interface ITokenProtector
	{
		/// <summary>
		/// Зашифровать токен для хранения.
		/// Формат: v1:{base64(iv)}:{base64(ciphertext)}:{base64(hmac)}
		/// </summary>
		string Protect(string token);

		/// <summary>
		/// Расшифровать токен из хранилища.
		/// Значения без префикса "v1:" (legacy plaintext) возвращаются как есть
		/// </summary>
		string Unprotect(string protectedToken);
	}
}
