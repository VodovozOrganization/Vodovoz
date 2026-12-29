using System;
using Diadoc.Api.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DiadocApi.CryptoPro
{
	/// <summary>
	/// Регистрация криптографии Диадока через КриптоПро
	/// </summary>
	public static class DependencyInjection
	{
		/// <summary>
		/// Регистрирует <see cref="ICrypt"/> поверх КриптоПро.
		/// Настройки берутся из секции <see cref="DiadocCryptoProOptions.Path"/>
		/// </summary>
		public static IServiceCollection AddDiadocCryptoProCrypt(
			this IServiceCollection services,
			IConfiguration configuration)
		{
			if(configuration == null)
			{
				throw new ArgumentNullException(nameof(configuration));
			}

			var options = new DiadocCryptoProOptions();
			configuration.Bind(DiadocCryptoProOptions.Path, options);

			services.AddSingleton(options);
			services.AddSingleton<ICrypt, DiadocCryptoProCrypt>();

			return services;
		}
	}
}
