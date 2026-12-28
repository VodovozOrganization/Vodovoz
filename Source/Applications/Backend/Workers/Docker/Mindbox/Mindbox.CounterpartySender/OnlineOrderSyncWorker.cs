using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mindbox.Library.Services;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Database.Mindbox;

namespace Mindbox.CounterpartySender
{
	/// <summary>
	/// Периодически ставит зарегистрированные в Mindbox онлайн-заказы в очередь проверки изменений
	/// </summary>
	public sealed class OnlineOrderSyncWorker : BackgroundService
	{
		private static readonly TimeSpan Delay = TimeSpan.FromMinutes(1);
		private const int BatchSize = 100;
		private const int DefaultSyncTimeoutMinutes = 10;

		private readonly IServiceScopeFactory _scopeFactory;
		private readonly ILogger<OnlineOrderSyncWorker> _logger;

		/// <summary>
		/// Создаёт воркер постановки онлайн-заказов в очередь Mindbox
		/// </summary>
		/// <param name="scopeFactory">Фабрика DI-областей</param>
		/// <param name="logger">Логгер</param>
		public OnlineOrderSyncWorker(
			IServiceScopeFactory scopeFactory,
			ILogger<OnlineOrderSyncWorker> logger)
		{
			_scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <summary>
		/// Запускает цикл постановки изменённых заказов в очередь
		/// </summary>
		/// <param name="stoppingToken">Токен остановки воркера</param>
		/// <returns>Задача работы воркера</returns>
		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while(!stoppingToken.IsCancellationRequested)
			{
				try
				{
					using(var scope = _scopeFactory.CreateScope())
					{
						var settings = scope.ServiceProvider.GetRequiredService<IMindboxSettings>();

						if(settings.IsEnabled && settings.BonusProgramEnabled)
						{
							await ProcessBatchAsync(scope.ServiceProvider, settings, stoppingToken)
								.ConfigureAwait(false);
						}
					}
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch(Exception ex)
				{
					_logger.LogError(ex, "Ошибка постановки онлайн-заказов в очередь Mindbox");
				}

				try
				{
					await Task.Delay(Delay, stoppingToken).ConfigureAwait(false);
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					break;
				}
			}
		}

		private async Task ProcessBatchAsync(
			IServiceProvider services,
			IMindboxSettings settings,
			CancellationToken cancellationToken)
		{
			var unitOfWorkFactory = services.GetRequiredService<IUnitOfWorkFactory>();
			var enqueuer = services.GetRequiredService<IMindboxOnlineOrderEnqueuer>();
			var stateBuilder = services.GetRequiredService<IMindboxOnlineOrderStateBuilder>();

			var syncTimeoutMinutes = settings.OnlineOrderSyncTimeoutMinutes > 0
				? settings.OnlineOrderSyncTimeoutMinutes
				: DefaultSyncTimeoutMinutes;
			var maxRetryInterval = MindboxRetrySchedule
				.GetMaxInterval(
					settings.RetryScheduleMinutes,
					settings.RetryIntervalMinutes,
					settings.RetryMaxHours)
				.TotalMinutes;
			var effectiveSyncTimeoutMinutes = Math.Max(
				syncTimeoutMinutes,
				(int)Math.Ceiling(maxRetryInterval) + 1);
			var staleQueuedCutoff = DateTime.UtcNow.AddMinutes(-effectiveSyncTimeoutMinutes);
			var lastId = 0;

			while(true)
			{
				using(var unitOfWork = unitOfWorkFactory.CreateWithoutRoot("Постановка онлайн-заказов в очередь Mindbox"))
				{
					var orders = unitOfWork.Session.Query<OnlineOrder>()
						.Where(order =>
							order.Id > lastId
							&& order.MindboxState != null
							&& (order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.Sent
								|| ((order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.DataError
										|| order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.Error)
									&& order.MindboxState.MindboxOrderId != null
									&& order.OnlineOrderStatus == OnlineOrderStatus.Canceled)
								|| (order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.Queued
									&& (order.MindboxState.MindboxSyncRequestedAt == null
										|| order.MindboxState.MindboxSyncRequestedAt < staleQueuedCutoff))))
						.OrderBy(order => order.Id)
						.Take(BatchSize)
						.ToList();

					if(orders.Count > 0)
					{
						_logger.LogInformation(
							"Проверка онлайн-заказов Mindbox: выбрано {Count}, ids={OnlineOrderIds}",
							orders.Count,
							string.Join(",", orders.Select(order => order.Id)));
					}

					foreach(var order in orders)
					{
						if(order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.Queued)
						{
							await enqueuer.EnqueueAsync(
								unitOfWork,
								order,
								order.MindboxState.MindboxLastChangeAt ?? DateTime.UtcNow,
								cancellationToken,
								resetSyncRequestedAt: true).ConfigureAwait(false);

							_logger.LogWarning(
								"Онлайн-заказ {OnlineOrderId} повторно поставлен в очередь Mindbox: синхронизация зависла в Queued с {RequestedAt}",
								order.Id,
								order.MindboxState.MindboxSyncRequestedAt);

							continue;
						}

						MindboxOnlineOrderState current = null;

						if(order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.Sent
							&& !string.IsNullOrWhiteSpace(order.MindboxState.MindboxSnapshot))
						{
							var snapshot = MindboxOnlineOrderStateComparer.DeserializeSnapshot(
								order.MindboxState.MindboxSnapshot);

							if(snapshot != null
								&& snapshot.Status == MindboxOrderLineStatus.Canceled
								&& order.Orders.Any()
								&& order.Orders.All(linkedOrder => linkedOrder.OrderStatus == OrderStatus.Canceled))
							{
								_logger.LogInformation(
									"Онлайн-заказ {OnlineOrderId}: snapshot Canceled, все связанные ERP-заказы отменены — пропускаем",
									order.Id);
								continue;
							}

							if(snapshot != null)
							{
								current = stateBuilder.BuildState(order);

								if(!MindboxOnlineOrderStateComparer.HasChanges(snapshot, current))
								{
									_logger.LogInformation(
										"Онлайн-заказ {OnlineOrderId}: изменений нет, snapshot={SnapshotStatus}, current={CurrentStatus} — пропускаем",
										order.Id,
										snapshot.Status,
										current?.Status);
									continue;
								}
							}
						}

						await enqueuer.EnqueueAsync(
							unitOfWork,
							order,
							order.MindboxState.MindboxLastChangeAt ?? DateTime.UtcNow,
							cancellationToken).ConfigureAwait(false);

						_logger.LogInformation(
							"Онлайн-заказ {OnlineOrderId} поставлен в очередь: snapshot={SnapshotStatus}, current={CurrentStatus}, transactionId={TransactionId}",
							order.Id,
							MindboxOnlineOrderStateComparer.DeserializeSnapshot(order.MindboxState.MindboxSnapshot)?.Status,
							current?.Status,
							order.MindboxTransactionId);
					}

					if(orders.Count > 0)
					{
						await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
					}

					if(orders.Count < BatchSize)
					{
						break;
					}

					lastId = orders[orders.Count - 1].Id;
				}
			}
		}
	}
}
