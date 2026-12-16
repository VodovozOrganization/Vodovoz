using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using CryptoPro.Security.Cryptography;
using CryptoPro.Security.Cryptography.Pkcs;
using CryptoPro.Security.Cryptography.X509Certificates;
using Diadoc.Api.Cryptography;

namespace DiadocApi.CryptoPro
{
	/// <summary>
	/// Реализация криптографии Диадока через КриптоПро.
	/// Сертификаты читаются из PFX-файлов, указанных в настройках
	/// </summary>
	public class DiadocCryptoProCrypt : ICrypt
	{
		private readonly object _syncRoot = new();
		private readonly List<CpX509Certificate2> _certificates = new();
		private readonly Dictionary<string, CpX509Certificate2> _certificatesByThumbprint =
			new(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, CpX509Certificate2> _certificatesByRawData =
			new(StringComparer.OrdinalIgnoreCase);

		public Dictionary<string, CpX509Certificate2> CertificatesByRawData => _certificatesByRawData;

		/// <summary>
		/// Загружает сертификаты из настроек
		/// </summary>
		public DiadocCryptoProCrypt(DiadocCryptoProOptions options)
		{
			if(options == null)
			{
				throw new ArgumentNullException(nameof(options));
			}

			foreach(var certificate in options.Certificates)
			{
				if(string.IsNullOrWhiteSpace(certificate.Path))
				{
					continue;
				}

				var gostCertificate = new CpX509Certificate2(
					certificate.Path,
					certificate.Password,
					X509KeyStorageFlags.EphemeralKeySet);

				_certificates.Add(gostCertificate);
				_certificatesByRawData[ToKey(gostCertificate.RawData)] = gostCertificate;
				_certificatesByThumbprint[gostCertificate.Thumbprint] = gostCertificate;

				if(!string.IsNullOrWhiteSpace(certificate.Thumbprint))
				{
					_certificatesByThumbprint[certificate.Thumbprint] = gostCertificate;
				}
			}

		}

		/// <inheritdoc/>
		public byte[] Sign(byte[] content, byte[] certificateContent)
		{
			var certificate = FindByRawData(certificateContent);

			var signedCms = new CpSignedCms(new ContentInfo(content), false);
			signedCms.ComputeSignature(new CpCmsSigner(certificate));

			return signedCms.Encode();
		}

		/// <inheritdoc/>
		public List<byte[]> VerifySignature(byte[] content, byte[] signatures)
		{
			var signedCms = new CpSignedCms(new ContentInfo(content), true);
			signedCms.Decode(signatures);
			signedCms.CheckSignature(true);

			return signedCms.SignerInfos
				.Cast<SignerInfo>()
				.Select(signerInfo => signerInfo.Certificate?.RawData)
				.Where(rawData => rawData != null)
				.ToList();
		}

		/// <inheritdoc/>
		public byte[] Decrypt(byte[] encryptedContent, bool userLocalSystemStorage = false)
		{
			var envelopedCms = new CpEnvelopedCms();
			envelopedCms.Decode(encryptedContent);

			for(var index = 0; index < envelopedCms.RecipientInfos.Count; index++)
			{
				try
				{
					envelopedCms.Decrypt(envelopedCms.RecipientInfos[index]);

					return envelopedCms.ContentInfo.Content;
				}
				catch(CryptographicException)
				{
				}
			}

			throw new CryptographicException(
				"Не удалось расшифровать документ ни одним из сертификатов DiadocCryptoProOptions");
		}

		/// <inheritdoc/>
		public List<X509Certificate2> GetPersonalCertificates(
			bool onlyWithPrivateKey,
			bool useLocalSystemStorage = false)
		{
			lock(_syncRoot)
			{
				return _certificates
					.Where(certificate => !onlyWithPrivateKey || certificate.HasPrivateKey)
					.Select(certificate => new X509Certificate2(certificate.RawData))
					.ToList();
			}
		}

		/// <inheritdoc/>
		public X509Certificate2 GetCertificateWithPrivateKey(
			string thumbprint,
			bool useLocalSystemStorage = false)
		{
			lock(_syncRoot)
			{
				if(_certificatesByThumbprint.TryGetValue(thumbprint, out var certificate))
				{
					return new X509Certificate2(certificate.RawData);
				}
			}

			throw new InvalidOperationException(
				$"Не найден сертификат с отпечатком {thumbprint} в DiadocCryptoProOptions");
		}

		private CpX509Certificate2 FindByRawData(byte[] certificateContent)
		{
			if(certificateContent == null)
			{
				throw new ArgumentNullException(nameof(certificateContent));
			}

			lock(_syncRoot)
			{
				if(CertificatesByRawData.TryGetValue(ToKey(certificateContent), out var certificate))
				{
					return certificate;
				}
			}

			throw new InvalidOperationException(
				"Сертификат для подписи не найден среди загруженных в DiadocCryptoProOptions");
		}

		private static string ToKey(byte[] rawData)
		{
			return Convert.ToBase64String(rawData);
		}
	}
}
