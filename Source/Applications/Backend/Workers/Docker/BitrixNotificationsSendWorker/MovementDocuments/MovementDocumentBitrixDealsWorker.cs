using BitrixNotificationsSend.Library.Options;
using BitrixNotificationsSend.Library.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Infrastructure;
using Vodovoz.Settings.Notifications;
using Vodovoz.Zabbix.Sender;

namespace BitrixNotificationsSendWorker.MovementDocuments
{
	/// <summary>
	/// Воркер создания сделок по перемещениям в Битрикс24
	/// </summary>
	public class MovementDocumentBitrixDealsWorker : TimerBackgroundServiceBase
	{
		private readonly ILogger<MovementDocumentBitrixDealsWorker> _logger;
		private readonly IOptions<MovementDocumentBitrixDealsOptions> _options;
		private readonly IServiceScopeFactory _serviceScopeFactory;
		private readonly IZabbixSender _zabbixSender;

		public MovementDocumentBitrixDealsWorker(
			ILogger<MovementDocumentBitrixDealsWorker> logger,
			IOptions<MovementDocumentBitrixDealsOptions> options,
			IServiceScopeFactory serviceScopeFactory,
			IZabbixSender zabbixSender)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
			_zabbixSender = zabbixSender ?? throw new ArgumentNullException(nameof(zabbixSender));
		}

		protected override TimeSpan Interval => _options.Value.Interval;

		protected override async Task DoWork(CancellationToken stoppingToken)
		{
			using var scope = _serviceScopeFactory.CreateScope();

			try
			{
				var bitrixNotificationsSendSettings = scope.ServiceProvider.GetRequiredService<IBitrixNotificationsSendSettings>();

				if(!bitrixNotificationsSendSettings.MovementDocumentDealsSendEnabled)
				{
					_logger.LogInformation("Работа воркера создания сделок по перемещениям отключена в настройках");
					await _zabbixSender.SendIsHealthyAsync(nameof(MovementDocumentBitrixDealsWorker), stoppingToken);

					return;
				}

				var dealsService = scope.ServiceProvider.GetRequiredService<IMovementDocumentBitrixDealsService>();

				await dealsService.SendNotCreatedDeals(stoppingToken);

				await _zabbixSender.SendIsHealthyAsync(nameof(MovementDocumentBitrixDealsWorker), stoppingToken);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Ошибка создания сделок по перемещениям");

				await _zabbixSender.SendProblemMessageAsync(
					nameof(MovementDocumentBitrixDealsWorker),
					ZabixSenderMessageType.Problem,
					$"Ошибка создания сделок по перемещениям: {ex.Message}",
					stoppingToken);
			}
		}
	}
}
