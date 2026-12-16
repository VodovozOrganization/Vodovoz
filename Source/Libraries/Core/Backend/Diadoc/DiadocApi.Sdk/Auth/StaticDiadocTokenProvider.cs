using System;
using System.Threading;
using System.Threading.Tasks;
using DiadocApi.Sdk.Configs;

namespace DiadocApi.Sdk.Auth
{
	/// <summary>
	/// Отдаёт заранее известный access-токен из настроек.
	/// Подходит для отладки и ручных проверок, не обновляет токен автоматически
	/// </summary>
	public class StaticDiadocTokenProvider : IDiadocBearerTokenProvider
	{
		private readonly DiadocApiOptions _options;

		public StaticDiadocTokenProvider(DiadocApiOptions options)
		{
			_options = options ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc/>
		public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
		{
			if(string.IsNullOrWhiteSpace(_options.AccessToken))
			{
				throw new DiadocAuthenticationException("Не задан access-токен Диадока (DiadocApiOptions:AccessToken)");
			}

			return Task.FromResult(_options.AccessToken);
		}

		/// <inheritdoc/>
		public void Invalidate()
		{
		}
	}
}
