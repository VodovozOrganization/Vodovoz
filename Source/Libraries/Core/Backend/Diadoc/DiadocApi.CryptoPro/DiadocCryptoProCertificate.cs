namespace DiadocApi.CryptoPro
{
	/// <summary>
	/// Описание сертификата для подписи и расшифровки документов
	/// </summary>
	public class DiadocCryptoProCertificate
	{
		/// <summary>
		/// Отпечаток сертификата
		/// </summary>
		public string Thumbprint { get; set; }

		/// <summary>
		/// Путь к PFX-файлу с сертификатом и закрытым ключом
		/// </summary>
		public string Path { get; set; }

		/// <summary>
		/// Пароль PFX-файла
		/// </summary>
		public string Password { get; set; }
	}
}
