using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vodovoz.Core.Domain.Payments.RecurrentPayments;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.Protection
{
	public static class TokenProtectionDependencyInjection
	{
		/// <summary>
		/// Регистрация защиты токенов рекуррентных платежей.
		/// Ключи читаются из секции appsettings "TokenProtection" (Key Vault - позже)
		/// </summary>
		public static IServiceCollection AddTokenProtection(
			this IServiceCollection serviceCollection,
			IConfiguration configuration
		)
		{
			var options = new TokenProtectionOptions();
			configuration.GetSection(TokenProtectionOptions.SectionName).Bind(options);

			serviceCollection.AddSingleton(options);
			serviceCollection.AddSingleton<ITokenProtector, AesTokenProtector>();

			return serviceCollection;
		}
	}
}
