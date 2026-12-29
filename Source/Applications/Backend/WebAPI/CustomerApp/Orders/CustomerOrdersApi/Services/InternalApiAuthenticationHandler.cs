using System;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vodovoz.Settings;
using Vodovoz.Settings.CustomerOrders;

namespace CustomerOrdersApi.Services
{
	/// <summary>
	/// Аутентификация внутренних запросов по API-ключу
	/// </summary>
	public sealed class InternalApiAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
	{
		public const string SchemeName = "InternalApi";
		public const string HeaderName = "X-Internal-Api-Key";

		private readonly ICustomerOrdersApiSettings _settings;

		public InternalApiAuthenticationHandler(
			IOptionsMonitor<AuthenticationSchemeOptions> options,
			ILoggerFactory logger,
			UrlEncoder encoder,
			ISystemClock clock,
			ICustomerOrdersApiSettings settings)
			: base(options, logger, encoder, clock)
		{
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
		}

		protected override Task<AuthenticateResult> HandleAuthenticateAsync()
		{
			string expectedToken;

			try
			{
				expectedToken = _settings.InternalToken;
			}
			catch(SettingException exception)
			{
				Logger.LogError(exception, "Не настроен внутренний токен CustomerOrdersApi");
				return Task.FromResult(AuthenticateResult.Fail("Internal API token is not configured"));
			}

			if(string.IsNullOrWhiteSpace(expectedToken))
			{
				Logger.LogError("Не настроен внутренний токен CustomerOrdersApi");
				return Task.FromResult(AuthenticateResult.Fail("Internal API token is not configured"));
			}

			if(!Request.Headers.TryGetValue(HeaderName, out var headerValues))
			{
				return Task.FromResult(AuthenticateResult.Fail("Internal API token is missing"));
			}

			var providedToken = headerValues.ToString();

			if(string.IsNullOrWhiteSpace(providedToken)
				|| !CryptographicOperations.FixedTimeEquals(
					Encoding.UTF8.GetBytes(providedToken),
					Encoding.UTF8.GetBytes(expectedToken)))
			{
				Logger.LogWarning("Неверный внутренний токен CustomerOrdersApi");
				return Task.FromResult(AuthenticateResult.Fail("Internal API token is invalid"));
			}

			var claims = new[] { new Claim(ClaimTypes.Name, SchemeName) };
			var identity = new ClaimsIdentity(claims, SchemeName);
			var principal = new ClaimsPrincipal(identity);
			var ticket = new AuthenticationTicket(principal, SchemeName);

			return Task.FromResult(AuthenticateResult.Success(ticket));
		}
	}
}
