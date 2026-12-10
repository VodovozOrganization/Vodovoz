using Edo.Problem.Routine.Options;
using Edo.Problem.Routine.Services.ReceiptFailedProblem;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Infrastructure;
using Vodovoz.Zabbix.Sender;

namespace Edo.Problem.Routine.Worker
{
	/// <summary>
	/// Фоновый сервис плановой проверки и переотправки чеков с ошибками фискализации (Failed)
	/// </summary>
	public class ReceiptFailedReprocessingWorker : TimerBackgroundServiceBase
	{
		private readonly ILogger<ReceiptFailedReprocessingWorker> _logger;
		private readonly IOptionsMonitor<ReceiptFailedReprocessingOptions> _options;
		private readonly IServiceScopeFactory _serviceScopeFactory;
		private readonly IReceiptReprocessingLockCoordinator _lockCoordinator;

		/// <summary>
		/// Конструктор фонового сервиса переобработки чеков с ошибками
		/// </summary>
		/// <param name="logger">Логгер</param>
		/// <param name="options">Монитор настроек переобработки</param>
		/// <param name="serviceScopeFactory">Фабрика областей видимости служб внедрения зависимостей</param>
		/// <param name="lockCoordinator">Координатор блокировки параллельного выполнения</param>
		public ReceiptFailedReprocessingWorker(
			ILogger<ReceiptFailedReprocessingWorker> logger,
			IOptionsMonitor<ReceiptFailedReprocessingOptions> options,
			IServiceScopeFactory serviceScopeFactory,
			IReceiptReprocessingLockCoordinator lockCoordinator)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
			_lockCoordinator = lockCoordinator ?? throw new ArgumentNullException(nameof(lockCoordinator));
		}

		/// <summary>
		/// Интервал между запусками переобработки
		/// </summary>
		protected override TimeSpan Interval => _options.CurrentValue.RunInterval;

		/// <inheritdoc/>
		protected override async Task DoWork(CancellationToken stoppingToken)
		{
			using var scope = _serviceScopeFactory.CreateScope();
			var zabbixSender = scope.ServiceProvider.GetRequiredService<IZabbixSender>();

			var isLockAcquired = await _lockCoordinator.TryAcquireLockAsync(stoppingToken);
			if(!isLockAcquired)
			{
				_logger.LogInformation("Переобработка чеков уже выполняется другим процессом или запросом, плановый запуск пропускается");
				await zabbixSender.SendIsHealthyAsync(nameof(ReceiptFailedReprocessingWorker), stoppingToken);
				return;
			}

			try
			{
				var reprocessingService = scope.ServiceProvider.GetRequiredService<IReceiptFailedReprocessingService>();

				_logger.LogInformation("Запуск плановой переобработки чеков со статусом Failed");

				var result = await reprocessingService.ProcessFailedDocumentsAsync(stoppingToken);

				_logger.LogInformation(
					"Плановая переобработка чеков завершена. Найдено: {Total}, успешно: {Success}, заменено кодов: {Codes}, ошибок: {Errors}",
					result.TotalFound,
					result.SuccessCount,
					result.ReplacedCodesCount,
					result.ErrorCount);

				await zabbixSender.SendIsHealthyAsync(nameof(ReceiptFailedReprocessingWorker), stoppingToken);
			}
			catch(OperationCanceledException)
			{
				_logger.LogInformation("Плановая переобработка чеков была отменена");
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка при выполнении плановой переобработки чеков с ошибками");
			}
			finally
			{
				await _lockCoordinator.ReleaseLockAsync();
			}
		}
	}
}
