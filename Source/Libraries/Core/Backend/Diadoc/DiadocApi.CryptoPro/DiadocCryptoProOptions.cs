using System.Collections.Generic;

namespace DiadocApi.CryptoPro
{
	/// <summary>
	/// Настройки криптографии Диадока через КриптоПро
	/// </summary>
	public class DiadocCryptoProOptions
	{
		/// <summary>
		/// Секция конфигурации с настройками
		/// </summary>
		public const string Path = "DiadocCryptoProOptions";

		/// <summary>
		/// Сертификаты, доступные для подписи и расшифровки
		/// </summary>
		public List<DiadocCryptoProCertificate> Certificates { get; set; } = new List<DiadocCryptoProCertificate>();
	}
}
