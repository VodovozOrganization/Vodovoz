using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.Protection
{
	/// <summary>
	/// AES-256-CBC + HMAC-SHA256 (Encrypt-then-MAC).
	/// Формат: v1:{base64(iv)}:{base64(ciphertext)}:{base64(hmac)}
	/// </summary>
	public class AesTokenProtector : ITokenProtector
	{
		private const string VersionPrefix = "v1:";
		private const int IvSizeInBytes = 16;
		private const int KeySizeInBytes = 32;

		private readonly ILogger<AesTokenProtector> _logger;
		private readonly bool _enabled;
		private readonly byte[] _encryptionKey;
		private readonly byte[] _hmacKey;

		public AesTokenProtector(ILogger<AesTokenProtector> logger, TokenProtectionOptions options)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));

			if(options is null)
			{
				throw new ArgumentNullException(nameof(options));
			}

			_enabled = options.Enabled;

			if(_enabled)
			{
				_encryptionKey = ParseKey(options.EncryptionKey, nameof(options.EncryptionKey));
				_hmacKey = ParseKey(options.HmacKey, nameof(options.HmacKey));
			}
		}

		public string Protect(string token)
		{
			if(string.IsNullOrWhiteSpace(token))
			{
				return token;
			}

			if(!_enabled)
			{
				return token;
			}

			using(var aes = System.Security.Cryptography.Aes.Create())
			{
				aes.KeySize = KeySizeInBytes * 8;
				aes.Mode = CipherMode.CBC;
				aes.Padding = PaddingMode.PKCS7;
				aes.Key = _encryptionKey;

				var plaintext = Encoding.UTF8.GetBytes(token);
				var ciphertext = aes.CreateEncryptor().TransformFinalBlock(plaintext, 0, plaintext.Length);
				var iv = aes.IV;

				var payload = Encoding.UTF8.GetBytes($"{VersionPrefix}{Convert.ToBase64String(iv)}:{Convert.ToBase64String(ciphertext)}");
				using(var hmac = new HMACSHA256(_hmacKey))
				{
					var signature = hmac.ComputeHash(payload);
					return $"{VersionPrefix}{Convert.ToBase64String(iv)}:{Convert.ToBase64String(ciphertext)}:{Convert.ToBase64String(signature)}";
				}
			}
		}

		public string Unprotect(string protectedToken)
		{
			if(string.IsNullOrWhiteSpace(protectedToken))
			{
				return protectedToken;
			}

			// legacy plaintext - возвращаем как есть
			if(!protectedToken.StartsWith(VersionPrefix, StringComparison.Ordinal))
			{
				return protectedToken;
			}

			if(!_enabled)
			{
				_logger.LogWarning("Защита токенов отключена, но в базе лежит зашифрованный токен");
				return protectedToken;
			}

			var parts = protectedToken.Split(':');
			if(parts.Length != 4)
			{
				_logger.LogError("Некорректный формат защищенного токена");
				return null;
			}

			try
			{
				var iv = Convert.FromBase64String(parts[1]);
				var ciphertext = Convert.FromBase64String(parts[2]);
				var signature = Convert.FromBase64String(parts[3]);

				var payload = Encoding.UTF8.GetBytes($"{VersionPrefix}{parts[1]}:{parts[2]}");
				using(var hmac = new HMACSHA256(_hmacKey))
				{
					var expected = hmac.ComputeHash(payload);
					if(!FixedTimeEquals(expected, signature))
					{
						_logger.LogError("HMAC защищенного токена не совпадает - возможная подмена данных");
						return null;
					}
				}

				using(var aes = System.Security.Cryptography.Aes.Create())
				{
					aes.KeySize = KeySizeInBytes * 8;
					aes.Mode = CipherMode.CBC;
					aes.Padding = PaddingMode.PKCS7;
					aes.Key = _encryptionKey;
					aes.IV = iv;

					var plaintext = aes.CreateDecryptor().TransformFinalBlock(ciphertext, 0, ciphertext.Length);
					return Encoding.UTF8.GetString(plaintext);
				}
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка расшифровки токена рекуррентного платежа");
				return null;
			}
		}

		private static byte[] ParseKey(string base64Key, string paramName)
		{
			if(string.IsNullOrWhiteSpace(base64Key))
			{
				throw new InvalidOperationException($"Секция {TokenProtectionOptions.SectionName}: не задан ключ {paramName}");
			}

			var key = Convert.FromBase64String(base64Key);
			if(key.Length != KeySizeInBytes)
			{
				throw new InvalidOperationException($"Секция {TokenProtectionOptions.SectionName}: ключ {paramName} должен быть {KeySizeInBytes} байт (Base64)");
			}

			return key;
		}

		/// <summary>
		/// Сравнение за фиксированное время (аналог CryptographicOperations.FixedTimeEquals, недоступен в netstandard2.0)
		/// </summary>
		private static bool FixedTimeEquals(byte[] left, byte[] right)
		{
			if(left.Length != right.Length)
			{
				return false;
			}

			var diff = 0;
			for(var i = 0; i < left.Length; i++)
			{
				diff |= left[i] ^ right[i];
			}

			return diff == 0;
		}
	}
}
