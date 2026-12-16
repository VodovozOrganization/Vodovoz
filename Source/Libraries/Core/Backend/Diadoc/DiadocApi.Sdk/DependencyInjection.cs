using System;
using System.Linq;
using Diadoc.Api;
using Diadoc.Api.Cryptography;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DiadocApi.Sdk
{
	/// <summary>
	/// Регистрация Диадока поверх официального SDK
	/// </summary>
	public static class DependencyInjection
	{
		/// <summary>
		/// Регистрирует SDK-клиент, беря настройки из секции <see cref="DiadocApiOptions.Path"/>
		/// </summary>
		public static IServiceCollection AddDiadocSdk(this IServiceCollection services, IConfiguration configuration)
		{
			if(configuration == null)
			{
				throw new ArgumentNullException(nameof(configuration));
			}

			return services.AddDiadocSdk(options => configuration.Bind(DiadocApiOptions.Path, options));
		}

		/// <summary>
		/// Регистрирует SDK-клиент, авторизацию и токен-провайдер.
		/// Требует зарегистрированный <see cref="ICrypt"/>; если его нет, регистрируется заглушка,
		/// которая умеет работать только с HTTP-операциями без подписи и расшифровки
		/// </summary>
		public static IServiceCollection AddDiadocSdk(this IServiceCollection services, Action<DiadocApiOptions> configure)
		{
			if(services == null)
			{
				throw new ArgumentNullException(nameof(services));
			}

			if(configure == null)
			{
				throw new ArgumentNullException(nameof(configure));
			}

			var options = new DiadocApiOptions();
			configure(options);

			services.TryAddSingleton(options);
			services.TryAddSingleton<IDiadocRefreshTokenStore>(
				_ => new InMemoryDiadocRefreshTokenStore(options.RefreshToken));

			RegisterTokenProvider(services, options);

			if(!services.Any(descriptor => descriptor.ServiceType == typeof(ICrypt)))
			{
				services.AddSingleton<ICrypt, UnsupportedDiadocCrypt>();
			}

			services.AddHttpClient("DiadocIdentity", client =>
			{
				client.BaseAddress = new Uri(options.IdentityServerBaseAddress);
			});

			services.TryAddSingleton<IDiadocApi>(serviceProvider =>
			{
				var diadocOptions = serviceProvider.GetRequiredService<DiadocApiOptions>();
				var crypt = serviceProvider.GetRequiredService<ICrypt>();
				var httpClient = new Diadoc.Api.Http.HttpClient(diadocOptions.BaseAddress);

				var httpApi = new DiadocHttpApi(
					diadocOptions.ClientId,
					httpClient,
					crypt,
					diadocOptions.ClientSecret,
					diadocOptions.IdentityServerBaseAddress)
				{
					UseOidc = diadocOptions.AuthenticationMode != DiadocAuthenticationMode.StaticAccessToken
				};

				return new Diadoc.Api.DiadocApi(httpApi);
			});

			return services;
		}

		private static void RegisterTokenProvider(IServiceCollection services, DiadocApiOptions options)
		{
			if(options.AuthenticationMode == DiadocAuthenticationMode.StaticAccessToken)
			{
				services.TryAddSingleton<IDiadocBearerTokenProvider>(_ => new StaticDiadocTokenProvider(options));
				return;
			}

			services.TryAddSingleton<IDiadocBearerTokenProvider>(serviceProvider =>
				ActivatorUtilities.CreateInstance<DiadocOpenIdTokenProvider>(serviceProvider));
		}
	}
}
