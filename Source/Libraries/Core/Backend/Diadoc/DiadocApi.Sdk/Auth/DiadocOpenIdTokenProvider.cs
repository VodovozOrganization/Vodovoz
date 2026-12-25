using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DiadocApi.Sdk.Configs;
using Microsoft.Extensions.Logging;

namespace DiadocApi.Sdk.Auth
{
	/// <summary>
	/// Получает access-токен по refresh-токену через OpenID Connect (Refresh Token Flow)
	/// и кэширует его до истечения срока действия.
	/// Токен обновляется заранее, за <see cref="DiadocApiOptions.TokenRefreshMarginSeconds"/> секунд
	/// </summary>
	public class DiadocOpenIdTokenProvider : IDiadocBearerTokenProvider
	{
		private const string IdentityHttpClientName = "DiadocIdentity";
		private readonly object _syncRoot = new object();
		private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);
		private readonly IHttpClientFactory _httpClientFactory;
		private readonly DiadocApiOptions _options;
		private readonly IDiadocRefreshTokenStore _refreshTokenStore;
		private readonly ILogger<DiadocOpenIdTokenProvider> _logger;

		private string _accessToken;
		private DateTime _accessTokenExpiresAtUtc;

		public DiadocOpenIdTokenProvider(
			IHttpClientFactory httpClientFactory,
			DiadocApiOptions options,
			IDiadocRefreshTokenStore refreshTokenStore,
			ILogger<DiadocOpenIdTokenProvider> logger = null)
		{
			_httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_refreshTokenStore = refreshTokenStore ?? throw new ArgumentNullException(nameof(refreshTokenStore));
			_logger = logger;
		}

		/// <inheritdoc/>
		public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
		{
			var accessToken = GetValidAccessToken();
			if(accessToken != null)
			{
				return accessToken;
			}

			await _refreshLock.WaitAsync(cancellationToken);

			try
			{
				accessToken = GetValidAccessToken();
				if(accessToken != null)
				{
					return accessToken;
				}

				using(await _refreshTokenStore.AcquireLockAsync(cancellationToken))
				{
					var token = await RequestAccessTokenAsync(cancellationToken);
					SaveAccessToken(token);

					return token.AccessToken;
				}
			}
			finally
			{
				_refreshLock.Release();
			}
		}

		/// <inheritdoc/>
		public void Invalidate()
		{
			lock(_syncRoot)
			{
				_accessToken = null;
				_accessTokenExpiresAtUtc = DateTime.MinValue;
			}
		}

		private string GetValidAccessToken()
		{
			lock(_syncRoot)
			{
				if(string.IsNullOrWhiteSpace(_accessToken))
				{
					return null;
				}

				var refreshAtUtc = _accessTokenExpiresAtUtc.AddSeconds(-_options.TokenRefreshMarginSeconds);

				return DateTime.UtcNow < refreshAtUtc ? _accessToken : null;
			}
		}

		private void SaveAccessToken(ConnectTokenResponse token)
		{
			lock(_syncRoot)
			{
				_accessToken = token.AccessToken;
				_accessTokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(token.ExpiresIn);
			}
		}

		private async Task<ConnectTokenResponse> RequestAccessTokenAsync(CancellationToken cancellationToken)
		{
			var refreshToken = await _refreshTokenStore.GetRefreshTokenAsync(cancellationToken);

			if(string.IsNullOrWhiteSpace(refreshToken))
			{
				refreshToken = _options.RefreshToken;
			}

			try
			{
				return await RequestAccessTokenCoreAsync(cancellationToken);
			}
			catch(DiadocAuthenticationException exception)
				when(exception.Message.Contains("invalid_grant"))
			{
				// Токен мог быть обновлён другим сервисом/процессом в общем хранилище.
				// Перечитываем его и делаем одну повторную попытку.
				var latestRefreshToken = await _refreshTokenStore.GetRefreshTokenAsync(cancellationToken);

				if(!string.IsNullOrWhiteSpace(latestRefreshToken)
					&& latestRefreshToken != refreshToken)
				{
					return await RequestAccessTokenCoreAsync(cancellationToken);
				}

				throw;
			}
		}

		private async Task<ConnectTokenResponse> RequestAccessTokenCoreAsync(CancellationToken cancellationToken)
		{
			var refreshToken = await _refreshTokenStore.GetRefreshTokenAsync(cancellationToken);

			if(string.IsNullOrWhiteSpace(refreshToken))
			{
				refreshToken = _options.RefreshToken;
			}

			if(string.IsNullOrWhiteSpace(refreshToken))
			{
				throw new DiadocAuthenticationException(
					"Не задан refresh-токен Диадока. Укажите DiadocApiOptions:RefreshToken или сохраните его в IDiadocRefreshTokenStore");
			}

			if(string.IsNullOrWhiteSpace(_options.ClientId) || string.IsNullOrWhiteSpace(_options.ClientSecret))
			{
				throw new DiadocAuthenticationException(
					"Не заданы ClientId и ClientSecret интеграции Диадока (DiadocApiOptions)");
			}

			var client = _httpClientFactory.CreateClient(IdentityHttpClientName);

			using(var content = new FormUrlEncodedContent(new[]
			{
				new System.Collections.Generic.KeyValuePair<string, string>("grant_type", "refresh_token"),
				new System.Collections.Generic.KeyValuePair<string, string>("client_id", _options.ClientId),
				new System.Collections.Generic.KeyValuePair<string, string>("client_secret", _options.ClientSecret),
				new System.Collections.Generic.KeyValuePair<string, string>("refresh_token", refreshToken)
			}))
			using(var response = await client.PostAsync("connect/token", content, cancellationToken))
			{
				var responseBody = await response.Content.ReadAsStringAsync();

				if(!response.IsSuccessStatusCode)
				{
					throw new DiadocAuthenticationException(
						$"Не удалось получить access-токен Диадока. Код ответа: {(int)response.StatusCode}. Ответ: {responseBody}");
				}

				ConnectTokenResponse token;

				try
				{
					token = System.Text.Json.JsonSerializer.Deserialize<ConnectTokenResponse>(responseBody);
				}
				catch(Exception exception)
				{
					throw new DiadocAuthenticationException(
						$"Не удалось разобрать ответ OpenID Провайдера Диадока: {exception.Message}");
				}

				if(token == null || string.IsNullOrWhiteSpace(token.AccessToken))
				{
					throw new DiadocAuthenticationException("OpenID Провайдер Диадока вернул пустой access-токен");
				}

				if(!string.IsNullOrWhiteSpace(token.RefreshToken) && token.RefreshToken != refreshToken)
				{
					await _refreshTokenStore.SaveRefreshTokenAsync(token.RefreshToken, cancellationToken);

					if(_logger != null)
					{
						_logger.LogDebug("Refresh-токен Диадока обновлён");
					}
				}

				return token;
			}
		}
	}
}
