using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Mindbox.Library.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mindbox.CounterpartySender
{
	/// <summary>
	/// Публикует новых контрагентов в outbox Mindbox.
	/// Отправку сообщений в Mindbox выполняет потребитель MassTransit.
	/// </summary>
	public class CounterpartySenderWorker : BackgroundService
	{
		private readonly ILogger<CounterpartySenderWorker> _logger;
		private readonly IServiceScopeFactory _scopeFactory;
		private readonly CounterpartySenderWorkerOptions _options;

		public CounterpartySenderWorker(
			ILogger<CounterpartySenderWorker> logger,
			IServiceScopeFactory scopeFactory,
			IOptions<CounterpartySenderWorkerOptions> options)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
			_options = options?.Value ?? throw new ArgumentNullException(nameof(options));
		}

		/// <inheritdoc />
		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			_logger.LogInformation("Воркер отправки контрагентов в Mindbox запущен");
			var delaySeconds = _options.DelaySeconds > 0
				? _options.DelaySeconds
				: CounterpartySenderWorkerOptions.DefaultDelaySeconds;
			var delay = TimeSpan.FromSeconds(delaySeconds);

			while(!stoppingToken.IsCancellationRequested)
			{
				try
				{
					using var scope = _scopeFactory.CreateScope();
					var enqueuer = scope.ServiceProvider.GetRequiredService<IMindboxCounterpartyEnqueuer>();
					var enqueued = await enqueuer.EnqueueNewCounterpartiesAsync(stoppingToken);

					if(enqueued > 0)
					{
						_logger.LogInformation("Добавлено в очередь Mindbox: {Count}", enqueued);
					}
				}
				catch(OperationCanceledException)
				{
					break;
				}
				catch(Exception ex)
				{
					_logger.LogError(ex, "Ошибка постановки контрагентов в очередь Mindbox");
				}

				try
				{
					await Task.Delay(delay, stoppingToken);
				}
				catch(OperationCanceledException)
				{
					break;
				}
			}
		}
	}
}
