using System;
using System.Threading;
using System.Threading.Tasks;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DiadocApi.Services
{
	/// <summary>
	/// Периодически обновляет refresh-токен, пока сервис запущен
	/// </summary>
	public class DiadocTokenKeepAliveService : BackgroundService
	{
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly ILogger<DiadocTokenKeepAliveService> _logger;

		public DiadocTokenKeepAliveService(
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			ILogger<DiadocTokenKeepAliveService> logger)
		{
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			if(_options.TokenKeepAliveIntervalHours <= 0)
			{
				return;
			}

			var interval = TimeSpan.FromHours(_options.TokenKeepAliveIntervalHours);

			while(!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await Task.Delay(interval, stoppingToken);
					_tokenProvider.Invalidate();
					await _tokenProvider.GetAccessTokenAsync(stoppingToken);
					_logger.LogDebug("Токен Диадока обновлён фоновым сервисом");
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Ошибка фонового обновления токена Диадока");
				}
			}
		}
	}
}
