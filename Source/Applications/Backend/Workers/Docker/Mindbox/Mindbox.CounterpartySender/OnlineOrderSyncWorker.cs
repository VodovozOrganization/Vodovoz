using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mindbox.Library;
using Mindbox.Library.Services;
using NHibernate;
using NHibernate.Linq;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Database.Mindbox;
using Vodovoz.Settings.OnlineOrders;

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
				AND s.mindbox_status IN ('Sent', 'DataError', 'Error', 'Queued')
				AND s.awaiting_client_since IS NULL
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
						AND NOT
						(
							s.mindbox_snapshot IS NULL
							AND o.online_order_status = 'Canceled'
							AND (s.mindbox_order_id IS NULL OR s.mindbox_order_id <= 0)
						)
						AND
						(
							(
								s.mindbox_order_id IS NOT NULL
								AND o.online_order_status = 'Canceled'
							)
							OR
							(
								s.mindbox_last_attempt_at IS NOT NULL
								AND EXISTS
								(
									SELECT 1
									FROM orders AS ro
									WHERE ro.online_order_id = o.id
										AND
										(
											ro.version > DATE_SUB(
												ADDTIME(s.mindbox_last_attempt_at, TIMEDIFF(NOW(), UTC_TIMESTAMP())),
												INTERVAL 5 SECOND)
											OR ro.last_edited_time > DATE_SUB(
												ADDTIME(s.mindbox_last_attempt_at, TIMEDIFF(NOW(), UTC_TIMESTAMP())),
												INTERVAL 5 SECOND)
										)
								)
							)
							OR
							(
								s.mindbox_attempts < :maxErrorAttempts
								AND
								(
									s.mindbox_last_attempt_at IS NULL
									OR TIMESTAMPDIFF(MINUTE, s.mindbox_last_attempt_at, :nowUtc)
										>= LEAST(
											:retryIntervalMinutes * s.mindbox_attempts,
											:maxRetryMinutes)
								)
							)
						)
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
			var loyaltyOrderService = services.GetRequiredService<IMindboxAuthorizedLoyaltyOrderService>();
			var cancellationReasonSettings = services.GetRequiredService<IOnlineOrderCancellationReasonSettings>();
			var staleQueuedCutoff = CalculateStaleQueuedCutoff(settings);
			var nowUtc = DateTime.UtcNow;
			var maxErrorAttempts = Math.Max(1, settings.OnlineOrderErrorRetryMaxAttempts);
			var retryIntervalMinutes = Math.Max(1, settings.RetryIntervalMinutes);
			var maxRetryMinutes = Math.Max(
				retryIntervalMinutes,
				settings.RetryMaxHours * 60);
			var lastId = 0;

			await CancelTimedOutAwaitingOrdersAsync(
				unitOfWorkFactory,
				loyaltyOrderService,
				cancellationReasonSettings,
				settings,
				cancellationToken).ConfigureAwait(false);

			while(true)
			{
				using(var unitOfWork = unitOfWorkFactory.CreateWithoutRoot("Постановка онлайн-заказов в очередь Mindbox"))
				{
					var orders = GetCandidateOrders(
						unitOfWork,
						lastId,
						staleQueuedCutoff,
						nowUtc,
						maxErrorAttempts,
						retryIntervalMinutes,
						maxRetryMinutes);
					LogSelectedOrders(orders);

					foreach(var order in orders)
					{
						await ProcessOrderAsync(
							unitOfWork,
							order,
							stateBuilder,
							enqueuer,
							cancellationToken).ConfigureAwait(false);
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

		private async Task CancelTimedOutAwaitingOrdersAsync(
			IUnitOfWorkFactory unitOfWorkFactory,
			IMindboxAuthorizedLoyaltyOrderService loyaltyOrderService,
			IOnlineOrderCancellationReasonSettings cancellationReasonSettings,
			IMindboxSettings settings,
			CancellationToken cancellationToken)
		{
			var timeoutMinutes = Math.Max(1, settings.OnlineOrderAwaitingClientTimeoutMinutes);
			var cutoff = DateTime.UtcNow.AddMinutes(-timeoutMinutes);
			var lastId = 0;

			while(true)
			{
				using(var unitOfWork = unitOfWorkFactory.CreateWithoutRoot("Отмена онлайн-заказов, ожидающих клиента"))
				{
					var orders = unitOfWork.Session.Query<OnlineOrder>()
						.Where(order => order.Id > lastId
							&& order.MindboxState != null
							&& order.MindboxState.AwaitingClientSince != null
							&& order.MindboxState.AwaitingClientSince <= cutoff)
						.OrderBy(order => order.Id)
						.Take(BatchSize)
						.ToList();

					if(orders.Count == 0)
					{
						break;
					}

					var cancellationReason = await unitOfWork.Session
						.GetAsync<OnlineOrderCancellationReason>(
							cancellationReasonSettings.GetAwaitingClientCancellationReasonId,
							cancellationToken);

					if(cancellationReason is null)
					{
						_logger.LogError(
							"Не найдена причина отмены онлайн-заказа для заказов, ожидающих клиента. Автоматическая отмена ожидающих заказов отключена");
					}

					foreach(var order in orders)
					{
						var isPaid = order.OnlineOrderPaymentStatus == OnlineOrderPaymentStatus.Paid;
						var hasLinkedOrders = order.Orders?.Any() == true;
						var canAutoCancel = MindboxOnlineOrderRegistrationPolicy.CanAutoCancelAwaitingClientOrder(order);

						if(!canAutoCancel)
						{
							order.AwaitingClientSince = null;
							order.MindboxSyncRequestedAt = null;
							order.MindboxStatus = MindboxCounterpartyOutboxStatus.Error;
							unitOfWork.Save(order);

							_logger.LogWarning(
								"Онлайн-заказ {OnlineOrderId} после тайм-аута ожидания клиента снят с ожидания, синхронизация Mindbox будет продолжена: оплачен={IsPaid}, есть ERP-заказы={HasLinkedOrders}",
								order.Id,
								isPaid,
								hasLinkedOrders);

							continue;
						}

						if(cancellationReason is null)
						{
							continue;
						}

						MindboxOperationResult cancelResult = null;

						try
						{
							cancelResult = await loyaltyOrderService.CancelAsync(
								order.Id,
								Guid.NewGuid(),
								cancellationToken).ConfigureAwait(false);
						}
						catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
						{
							throw;
						}
						catch(Exception ex)
						{
							_logger.LogError(
								ex,
								"Не удалось отменить в Mindbox онлайн-заказ {OnlineOrderId} после тайм-аута ожидания клиента",
								order.Id);
						}

						var isCancellationConfirmed =
							MindboxOnlineOrderRegistrationPolicy.IsCancellationConfirmed(cancelResult);
						var shouldRetryCancellation = cancelResult is null || cancelResult.IsRetryable;

						order.OnlineOrderStatus = OnlineOrderStatus.Canceled;
						order.OnlineOrderCancellationReason = cancellationReason;
						order.MindboxSyncRequestedAt = null;

						if(isCancellationConfirmed || !shouldRetryCancellation)
						{
							order.AwaitingClientSince = null;
							order.MindboxStatus = MindboxCounterpartyOutboxStatus.Unknown;
						}
						else
						{
							order.MindboxStatus = MindboxCounterpartyOutboxStatus.Error;
						}

						if(cancelResult != null)
						{
							order.MindboxLastAttemptAt = DateTime.UtcNow;
							order.MindboxLastHttpStatusCode = cancelResult.HttpStatusCode;
							order.MindboxLastStatus = cancelResult.Status;
							order.MindboxLastErrorId = cancelResult.ErrorId;
							order.MindboxLastError = cancelResult.ErrorMessage;
						}

						unitOfWork.Save(order);

						if(isCancellationConfirmed)
						{
							_logger.LogInformation(
								"Онлайн-заказ {OnlineOrderId} отменён после тайм-аута ожидания клиента",
								order.Id);
						}
						else if(shouldRetryCancellation)
						{
							_logger.LogWarning(
								"Онлайн-заказ {OnlineOrderId} отменён локально после тайм-аута ожидания клиента; отмена в Mindbox будет повторена: {Error}",
								order.Id,
								cancelResult?.ErrorMessage);
						}
						else
						{
							_logger.LogWarning(
								"Онлайн-заказ {OnlineOrderId} отменён локально после тайм-аута ожидания клиента; Mindbox не подтвердил отмену: {Error}",
								order.Id,
								cancelResult?.ErrorMessage);
						}
					}

					await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

					if(orders.Count < BatchSize)
					{
						break;
					}

					lastId = orders[orders.Count - 1].Id;
				}
			}
		}

		private static DateTime CalculateStaleQueuedCutoff(IMindboxSettings settings)
		{
			var syncTimeoutMinutes = settings.OnlineOrderSyncTimeoutMinutes > 0
				? settings.OnlineOrderSyncTimeoutMinutes
				: DefaultSyncTimeoutMinutes;
			var maxRetryInterval = MindboxOnlineOrderSyncRetryPolicy.ShortRetryIntervals.Max().TotalMinutes;
			var effectiveSyncTimeoutMinutes = Math.Max(
				syncTimeoutMinutes,
				(int)Math.Ceiling(maxRetryInterval) + 1);

			return DateTime.UtcNow.AddMinutes(-effectiveSyncTimeoutMinutes);
		}

		private static List<OnlineOrder> GetCandidateOrders(
			IUnitOfWork unitOfWork,
			int lastId,
			DateTime staleQueuedCutoff,
			DateTime nowUtc,
			int maxErrorAttempts,
			int retryIntervalMinutes,
			int maxRetryMinutes)
		{
			var candidateIds = unitOfWork.Session
				.CreateSQLQuery(CandidateQuery)
				.AddScalar("id", NHibernateUtil.Int32)
				.SetInt32("lastId", lastId)
				.SetParameter("staleCutoff", staleQueuedCutoff, NHibernateUtil.DateTime)
				.SetParameter("nowUtc", nowUtc, NHibernateUtil.DateTime)
				.SetInt32("maxErrorAttempts", maxErrorAttempts)
				.SetInt32("retryIntervalMinutes", retryIntervalMinutes)
				.SetInt32("maxRetryMinutes", maxRetryMinutes)
				.List<int>();

			if(candidateIds.Count == 0)
			{
				return new List<OnlineOrder>();
			}

			return unitOfWork.Session.Query<OnlineOrder>()
				.Where(order => candidateIds.Contains(order.Id))
				.OrderBy(order => order.Id)
				.ToList();
		}

		private void LogSelectedOrders(IReadOnlyCollection<OnlineOrder> orders)
		{
			if(orders.Count == 0)
			{
				return;
			}

			_logger.LogInformation(
				"Проверка онлайн-заказов Mindbox: выбрано {Count}, ids={OnlineOrderIds}",
				orders.Count,
				string.Join(",", orders.Select(order => order.Id)));
		}

		private async Task ProcessOrderAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder order,
			IMindboxOnlineOrderStateBuilder stateBuilder,
			IMindboxOnlineOrderEnqueuer enqueuer,
			CancellationToken cancellationToken)
		{
			if(order.MindboxState.MindboxStatus == MindboxCounterpartyOutboxStatus.Queued)
			{
				await RequeueStaleOrderAsync(unitOfWork, order, enqueuer, cancellationToken)
					.ConfigureAwait(false);
				return;
			}

			if(TrySkipOrderWithoutChanges(unitOfWork, order, stateBuilder, out var current))
			{
				return;
			}

			await EnqueueOrderAsync(unitOfWork, order, current, enqueuer, cancellationToken)
				.ConfigureAwait(false);
		}

		private async Task RequeueStaleOrderAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder order,
			IMindboxOnlineOrderEnqueuer enqueuer,
			CancellationToken cancellationToken)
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
		}

		private bool TrySkipOrderWithoutChanges(
			IUnitOfWork unitOfWork,
			OnlineOrder order,
			IMindboxOnlineOrderStateBuilder stateBuilder,
			out MindboxOnlineOrderState current)
		{
			current = null;

			if(order.MindboxState.MindboxStatus != MindboxCounterpartyOutboxStatus.Sent
				|| string.IsNullOrWhiteSpace(order.MindboxState.MindboxSnapshot))
			{
				return false;
			}

			var snapshot = MindboxOnlineOrderStateComparer.DeserializeSnapshot(
				order.MindboxState.MindboxSnapshot);

			if(snapshot is null)
			{
				return false;
			}

			if(IsCanceledSnapshotForAllCanceledOrders(snapshot, order))
			{
				MarkOrderSkipped(unitOfWork, order);

				_logger.LogInformation(
					"Онлайн-заказ {OnlineOrderId}: snapshot Canceled, все связанные ERP-заказы отменены — пропускаем",
					order.Id);
				return true;
			}

			current = stateBuilder.BuildState(order);

			if(MindboxOnlineOrderStateComparer.HasChanges(snapshot, current))
			{
				return false;
			}

			MarkOrderSkipped(unitOfWork, order);

			_logger.LogInformation(
				"Онлайн-заказ {OnlineOrderId}: изменений нет, snapshot={SnapshotStatus}, current={CurrentStatus} — пропускаем",
				order.Id,
				snapshot.Status,
				current?.Status);
			return true;
		}

		private static bool IsCanceledSnapshotForAllCanceledOrders(
			MindboxOnlineOrderState snapshot,
			OnlineOrder order)
		{
			if(snapshot.Status != MindboxOrderLineStatus.Canceled)
			{
				return false;
			}

			if(order.OnlineOrderStatus == OnlineOrderStatus.Canceled)
			{
				return true;
			}

			if(order.Orders is null || !order.Orders.Any())
			{
				return false;
			}

			var undeliveryStatuses = OrderEntity.GetUndeliveryStatuses();

			return order.Orders.All(linkedOrder => undeliveryStatuses.Contains(linkedOrder.OrderStatus));
		}

		private static void MarkOrderSkipped(IUnitOfWork unitOfWork, OnlineOrder order)
		{
			order.MindboxLastChangeAt = DateTime.UtcNow;
			order.MindboxSyncRequestedAt = null;
			order.MindboxAttempts = 0;
			unitOfWork.Save(order);
		}

		private async Task EnqueueOrderAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder order,
			MindboxOnlineOrderState current,
			IMindboxOnlineOrderEnqueuer enqueuer,
			CancellationToken cancellationToken)
		{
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
	}
}
