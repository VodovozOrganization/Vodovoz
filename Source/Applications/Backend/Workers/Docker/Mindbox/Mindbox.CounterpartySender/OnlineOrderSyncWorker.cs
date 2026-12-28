using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mindbox.Library.Services;
using NHibernate;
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
		private const string CandidateQuery = @"
			SELECT o.id
			FROM online_orders AS o
			INNER JOIN online_order_mindbox_state AS s
				ON s.online_order_id = o.id
			LEFT JOIN
			(
				SELECT
					s2.online_order_id,
					DATE_SUB(
						ADDTIME(
							COALESCE(s2.mindbox_last_change_at, s2.mindbox_snapshot_updated_at),
							TIMEDIFF(NOW(), UTC_TIMESTAMP())),
						INTERVAL 5 SECOND) AS baseline_local
				FROM online_order_mindbox_state AS s2
				WHERE s2.mindbox_status = 'Sent'
			) AS b
				ON b.online_order_id = o.id
			WHERE o.id > :lastId
				AND
				(
					(
						s.mindbox_status = 'Sent'
						AND
						(
							s.mindbox_snapshot IS NULL
							OR CHAR_LENGTH(s.mindbox_snapshot) = 0
							OR b.baseline_local IS NULL
							OR o.version > b.baseline_local
							OR EXISTS
							(
								SELECT 1
								FROM orders AS ro
								WHERE ro.online_order_id = o.id
									AND
									(
										ro.version > b.baseline_local
										OR ro.last_edited_time > b.baseline_local
									)
							)
						)
					)
					OR
					(
						s.mindbox_status IN ('DataError', 'Error')
						AND s.mindbox_order_id IS NOT NULL
						AND o.online_order_status = 'Canceled'
					)
					OR
					(
						s.mindbox_status = 'Queued'
						AND
						(
							s.mindbox_sync_requested_at IS NULL
							OR s.mindbox_sync_requested_at < :staleCutoff
						)
					)
				)
			ORDER BY o.id
			LIMIT 100";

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
					var candidateIds = unitOfWork.Session
						.CreateSQLQuery(CandidateQuery)
						.AddScalar("id", NHibernateUtil.Int32)
						.SetInt32("lastId", lastId)
						.SetParameter("staleCutoff", staleQueuedCutoff, NHibernateUtil.DateTime)
						.List<int>();

					var orders = candidateIds.Count == 0
						? new List<OnlineOrder>()
						: unitOfWork.Session.Query<OnlineOrder>()
							.Where(order => candidateIds.Contains(order.Id))
							.OrderBy(order => order.Id)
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
							var previousRequestedAt = order.MindboxState.MindboxSyncRequestedAt;

							await enqueuer.EnqueueAsync(
								unitOfWork,
								order,
								order.MindboxState.MindboxLastChangeAt ?? DateTime.UtcNow,
								cancellationToken,
								resetSyncRequestedAt: true).ConfigureAwait(false);

							_logger.LogWarning(
								"Онлайн-заказ {OnlineOrderId} повторно поставлен в очередь Mindbox: синхронизация зависла в Queued с {RequestedAt}",
								order.Id,
								previousRequestedAt);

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
								order.MindboxLastChangeAt = DateTime.UtcNow;
								order.MindboxSyncRequestedAt = null;
								unitOfWork.Save(order);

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
									order.MindboxLastChangeAt = DateTime.UtcNow;
									order.MindboxSyncRequestedAt = null;
									unitOfWork.Save(order);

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
