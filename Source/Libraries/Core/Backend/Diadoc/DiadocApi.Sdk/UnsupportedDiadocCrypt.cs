using System;

namespace DiadocApi.Sdk
{
	/// <summary>
	/// Заглушка криптографии для сценариев, где SDK используется только для HTTP-операций.
	/// Любой вызов подписи или расшифровки завершится ошибкой
	/// </summary>
	public class UnsupportedDiadocCrypt : Diadoc.Api.Cryptography.ICrypt
	{
		private const string Message =
			"Криптография не настроена. Зарегистрируйте реализацию ICrypt (например, DiadocApi.CryptoPro) " +
			"или используйте SDK только для операций без подписи и расшифровки";

		/// <inheritdoc/>
		public byte[] Sign(byte[] content, byte[] certificateContent)
		{
			throw new NotSupportedException(Message);
		}

		/// <inheritdoc/>
		public System.Collections.Generic.List<byte[]> VerifySignature(byte[] content, byte[] signatures)
		{
			throw new NotSupportedException(Message);
		}

		/// <inheritdoc/>
		public byte[] Decrypt(byte[] encryptedContent, bool userLocalSystemStorage = false)
		{
			throw new NotSupportedException(Message);
		}

		/// <inheritdoc/>
		public System.Collections.Generic.List<System.Security.Cryptography.X509Certificates.X509Certificate2>
			GetPersonalCertificates(bool onlyWithPrivateKey, bool useLocalSystemStorage = false)
		{
			throw new NotSupportedException(Message);
		}

		/// <inheritdoc/>
		public System.Security.Cryptography.X509Certificates.X509Certificate2 GetCertificateWithPrivateKey(
			string thumbprint,
			bool useLocalSystemStorage = false)
		{
			throw new NotSupportedException(Message);
		}
	}
}
