using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoOrderChargingWorker.Config;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QS.DomainModel.UoW;
using Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Orders;
using Vodovoz.Settings.Sale;
using Vodovoz.Zabbix.Sender;

namespace AutoOrderChargingWorker
{
	/// <summary>
	/// Воркер автоматического списания средств по автозаказам (ТЗ 5904)
	/// Раз в тик выбирает онлайн-заказы автозаказов (шаблон Active/Paused, оплата online/sbp,
	/// есть токен рекуррентного платежа, дата доставки в горизонте [сегодня, сегодня+3 дня])
	/// и для каждого выполняет одну попытку списания по таймлайну (самая ранняя просроченная ненаписанная).
	/// </summary>
	public class AutoOrderChargingWorker : BackgroundService
	{
		private const int _candidateHorizonDays = 3;

		private readonly ILogger<AutoOrderChargingWorker> _logger;
		private readonly IServiceScopeFactory _scopeFactory;
		private readonly IOptionsMonitor<AutoOrderChargingWorkerOptions> _optionsMonitor;
		private readonly IZabbixSender _zabbixSender;

		public AutoOrderChargingWorker(
			ILogger<AutoOrderChargingWorker> logger,
			IServiceScopeFactory scopeFactory,
			IOptionsMonitor<AutoOrderChargingWorkerOptions> optionsMonitor,
			IZabbixSender zabbixSender)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
			_optionsMonitor = optionsMonitor ?? throw new ArgumentNullException(nameof(optionsMonitor));
			_zabbixSender = zabbixSender ?? throw new ArgumentNullException(nameof(zabbixSender));
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while(!stoppingToken.IsCancellationRequested)
			{
				await Task.Delay(
					TimeSpan.FromSeconds(_optionsMonitor.CurrentValue.PollingIntervalSeconds),
					stoppingToken);

				try
				{
					await ProcessTickAsync(stoppingToken);
					await _zabbixSender.SendIsHealthyAsync(nameof(AutoOrderChargingWorker), stoppingToken);
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					// штатная остановка
				}
				catch(Exception ex)
				{
					await _zabbixSender.SendProblemMessageAsync(
						nameof(AutoOrderChargingWorker),
						ZabixSenderMessageType.Problem,
						$"Ошибка при списаниях в автозаказах: {ex.Message}",
						stoppingToken);
				}
			}
		}

		private async Task ProcessTickAsync(CancellationToken cancellationToken)
		{
			using var scope = _scopeFactory.CreateScope();
			var serviceProvider = scope.ServiceProvider;

			var settings = serviceProvider.GetService<IAutoOrderChargingSettings>();

			if(!settings.IsEnabled)
			{
				return;
			}

			// таймлайн попыток и журнал списаний считаются в таймзоне из настроек воркера
			// (по умолчанию московское), независимо от таймзоны сервера
			var timeZone = AutoOrderChargingTime.ResolveTimeZone(_optionsMonitor.CurrentValue.TimeZoneId);
			var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
			var today = now.Date;

			var uowFactory = serviceProvider.GetService<IUnitOfWorkFactory>();
			var onlineOrderRepository = serviceProvider.GetService<IOnlineOrderRepository>();
			var processor = serviceProvider.GetService<IRecurrentPaymentChargeProcessor>();

			IEnumerable<int> autoOrderIds;

			using(var uow = uowFactory.CreateWithoutRoot())
			{
				autoOrderIds = onlineOrderRepository.GetOnlineOrderIdsForAutoCharge(uow, _candidateHorizonDays, today);
			}

			foreach(var autoOrderId in autoOrderIds)
			{
				cancellationToken.ThrowIfCancellationRequested();

				try
				{
					// на каждый заказ - своя единица работы: сбой одного заказа не откатывает остальные.
					// Если ProcessAsync бросит исключение, using dispose без CommitAsync откатывает транзакцию.
					using var uow = uowFactory.CreateWithoutRoot();

					var onlineOrder = serviceProvider
						.GetService<IGenericRepository<OnlineOrder>>()
						.Get(uow, x => x.Id == autoOrderId)
						.FirstOrDefault();

					if(onlineOrder is null)
					{
						continue;
					}

					var result = await processor.ProcessAsync(uow, onlineOrder, now, cancellationToken);
					await uow.CommitAsync(cancellationToken);

					//TODO уточнить у Кости, будем ли так делать
					// техническая ошибка после последней попытки - ошибка уходит в мониторинг (ТЗ 5904, п.3.4)
					/*if(result == AutoOrderChargeProcessingResult.TechnicalErrorAfterLastAttempt)
					{
						await _zabbixSender.SendProblemMessageAsync(
							nameof(AutoOrderChargingWorker),
							ZabixSenderMessageType.Problem,
							$"Техническая ошибка списания после последней попытки по онлайн заказу {onlineOrder.Id}",
							cancellationToken);
					}*/
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				catch(Exception ex)
				{
					_logger.LogError(ex, "Ошибка автосписания по онлайн заказу {OnlineOrderId}", autoOrderId);
				}
			}
		}
	}
}
