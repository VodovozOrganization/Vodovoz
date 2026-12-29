using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Mindbox.Library.Contracts;
using Mindbox.Library.Mapping;
using NHibernate;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Database.Mindbox;
using Vodovoz.Settings.Nomenclature;

namespace Mindbox.Library.Services
{
	/// <inheritdoc />
	public sealed class MindboxOnlineOrderSyncProcessor : IMindboxOnlineOrderSyncProcessor
	{
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IMindboxClient _client;
		private readonly IMindboxAuthorizedLoyaltyOrderService _loyaltyOrderService;
		private readonly IMindboxOnlineOrderStateBuilder _stateBuilder;
		private readonly IMindboxSettings _settings;
		private readonly INomenclatureSettings _nomenclatureSettings;
		private readonly ILogger<MindboxOnlineOrderSyncProcessor> _logger;

		public MindboxOnlineOrderSyncProcessor(
			IUnitOfWorkFactory unitOfWorkFactory,
			IMindboxClient client,
			IMindboxAuthorizedLoyaltyOrderService loyaltyOrderService,
			IMindboxOnlineOrderStateBuilder stateBuilder,
			IMindboxSettings settings,
			INomenclatureSettings nomenclatureSettings,
			ILogger<MindboxOnlineOrderSyncProcessor> logger)
		{
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_client = client ?? throw new ArgumentNullException(nameof(client));
			_loyaltyOrderService = loyaltyOrderService ?? throw new ArgumentNullException(nameof(loyaltyOrderService));
			_stateBuilder = stateBuilder ?? throw new ArgumentNullException(nameof(stateBuilder));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_nomenclatureSettings = nomenclatureSettings ?? throw new ArgumentNullException(nameof(nomenclatureSettings));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <inheritdoc />
		public async Task SyncAsync(int onlineOrderId, Guid transactionId, int retryAttempt, CancellationToken cancellationToken)
		{
			if(!_settings.IsEnabled)
			{
				_logger.LogWarning(
					"Интеграция Mindbox отключена, синхронизация онлайн-заказа {OnlineOrderId} пропущена",
					onlineOrderId);

				return;
			}

			// Сохранение результата после HTTP-запроса может столкнуться с параллельным
			// изменением онлайн-заказа (registrar, ERP-статус и т.п.).
			// Повторяем весь цикл с тем же transactionId: запрос в Mindbox идемпотентен.
			for(var attempt = 0; attempt < 2; attempt++)
			{
				try
				{
					await SyncCoreAsync(onlineOrderId, transactionId, retryAttempt, cancellationToken).ConfigureAwait(false);
					return;
				}
				catch(StaleObjectStateException) when(attempt == 0)
				{
					_logger.LogWarning(
						"Онлайн-заказ {OnlineOrderId} изменён параллельно во время синхронизации Mindbox. Повторяем.",
						onlineOrderId);
				}
			}
		}

		private async Task SyncCoreAsync(int onlineOrderId, Guid transactionId, int retryAttempt, CancellationToken cancellationToken)
		{
			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot("Синхронизация онлайн-заказа с Mindbox"))
			{
				var onlineOrder = unitOfWork.GetById<OnlineOrder>(onlineOrderId);

				if(onlineOrder is null)
				{
					_logger.LogWarning("Онлайн-заказ {OnlineOrderId} не найден", onlineOrderId);
					return;
				}

				if(transactionId == Guid.Empty)
				{
					transactionId = onlineOrder.MindboxTransactionId ?? Guid.NewGuid();
				}

				var now = DateTime.UtcNow;
				var snapshot = DeserializeSnapshot(onlineOrder.MindboxSnapshot);

				if(snapshot is null
					&& onlineOrder.MindboxTransactionId.HasValue)
				{
					// Создание заказа в Mindbox ещё не подтверждено снимком. Повторяем с тем же
					// transactionId, чтобы Mindbox не создавал заказ заново.
					transactionId = onlineOrder.MindboxTransactionId.Value;
				}

				var current = _stateBuilder.BuildState(onlineOrder);
				var linkedOrders = onlineOrder.Orders?.ToList();
				var undeliveryStatuses = OrderEntity.GetUndeliveryStatuses();
				var hasActiveLinkedOrders = MindboxOnlineOrderLinkedOrderPolicy.GetActiveOrders(linkedOrders).Count > 0;
				var canceledLinkedOrders = linkedOrders?
					.Where(order => undeliveryStatuses.Contains(order.OrderStatus))
					.ToList();

				var isSingleLinkedOrderCanceled = linkedOrders != null
					&& linkedOrders.Count == 1
					&& canceledLinkedOrders != null
					&& canceledLinkedOrders.Count == 1;

				var isAllLinkedOrdersCanceled = linkedOrders != null
					&& linkedOrders.Count > 0
					&& canceledLinkedOrders != null
					&& canceledLinkedOrders.Count == linkedOrders.Count;

				var isCanceled = onlineOrder.OnlineOrderStatus == OnlineOrderStatus.Canceled
					|| isSingleLinkedOrderCanceled
					|| isAllLinkedOrdersCanceled
					|| current.Status == MindboxOrderLineStatus.Canceled;

				if(isCanceled
					&& snapshot != null
					&& snapshot.Status == MindboxOrderLineStatus.Canceled)
				{
					// Отмена уже применена в Mindbox. Повторно не отправляем.
					onlineOrder.MindboxSyncRequestedAt = null;
					onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
					onlineOrder.MindboxLastAttemptAt = now;
					onlineOrder.MindboxAttempts = 0;
					Save(unitOfWork, onlineOrder);
					await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
					return;
				}

				if(snapshot is null && isCanceled)
				{
					if(onlineOrder.MindboxOrderId is null || onlineOrder.MindboxOrderId <= 0)
					{
						onlineOrder.MindboxSyncRequestedAt = null;
						onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Unknown;
						onlineOrder.MindboxLastAttemptAt = now;
						onlineOrder.MindboxLastError = "Заказ отменён до регистрации в Mindbox";
						Save(unitOfWork, onlineOrder);
						await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
						return;
					}

					// Заказ уже был создан в Mindbox, но снимок не сохранился из-за ошибки.
					// Отменяем его по текущему состоянию, используя MindboxOrderId заказа.
					await SendStatusAsync(
						unitOfWork, onlineOrder, null, current, transactionId, retryAttempt, MindboxOrderLineStatus.Canceled, true, cancellationToken)
						.ConfigureAwait(false);
					return;
				}

				if(snapshot is null)
				{
					await SendCreateAsync(unitOfWork, onlineOrder, current, transactionId, retryAttempt, cancellationToken)
						.ConfigureAwait(false);
					return;
				}

				if(isCanceled)
				{
					await SendStatusAsync(
						unitOfWork, onlineOrder, snapshot, current, transactionId, retryAttempt, MindboxOrderLineStatus.Canceled, true, cancellationToken)
						.ConfigureAwait(false);
					return;
				}

				var returnedOrders = linkedOrders?
					.Where(order => undeliveryStatuses.Contains(order.OrderStatus))
					.ToList();

				if(snapshot != null
					&& !hasActiveLinkedOrders
					&& returnedOrders != null
					&& returnedOrders.Count > 0
					&& snapshot.Lines != null
					&& snapshot.Lines.Any(line => line.Status == MindboxOrderLineStatus.OrderCompleted))
				{
					await SendStatusAsync(
						unitOfWork,
						onlineOrder,
						snapshot,
						current,
						transactionId,
						retryAttempt,
						MindboxOrderLineStatus.Returned,
						false,
						cancellationToken,
						current.Lines)
						.ConfigureAwait(false);
					return;
				}

				var nonCanceledUndeliveryOrders = linkedOrders?
					.Where(order => order.OrderStatus != OrderStatus.Canceled
						&& undeliveryStatuses.Contains(order.OrderStatus))
					.ToList();

				if(snapshot != null
					&& !hasActiveLinkedOrders
					&& nonCanceledUndeliveryOrders != null
					&& nonCanceledUndeliveryOrders.Count > 0
					&& (snapshot.Lines == null
						|| !snapshot.Lines.Any(line => line.Status == MindboxOrderLineStatus.OrderCompleted)))
				{
					// Недовоз до доставки: сначала фактическое количество (117), затем OrderCompleted (118).
					await SendCreateAsync(unitOfWork, onlineOrder, current, transactionId, retryAttempt, cancellationToken)
						.ConfigureAwait(false);

					if(onlineOrder.MindboxStatus == MindboxCounterpartyOutboxStatus.Sent)
					{
						var updatedSnapshot = DeserializeSnapshot(onlineOrder.MindboxSnapshot) ?? snapshot;

						await SendStatusAsync(
							unitOfWork,
							onlineOrder,
							updatedSnapshot,
							current,
							transactionId,
							retryAttempt,
							MindboxOrderLineStatus.OrderCompleted,
							true,
							cancellationToken)
							.ConfigureAwait(false);
					}

					return;
				}

				if(MindboxOnlineOrderStateComparer.HasCompositionChanges(snapshot, current))
				{
					if(IsLegacyOrderWithoutLineMapping(onlineOrder))
					{
						await MarkDataErrorAsync(
							unitOfWork,
							onlineOrder,
							"Не удалось однозначно сопоставить строки заказа Mindbox: заказ создан до запуска интеграции",
							cancellationToken)
							.ConfigureAwait(false);
						return;
					}

					if(snapshot.BonusesWrittenOff > 0 || current.BonusesWrittenOff > 0)
					{
						await MarkDataErrorAsync(
							unitOfWork,
							onlineOrder,
							"Состав онлайн-заказа изменился после отправки в Mindbox. Автоматический пересчёт списанных бонусов отключён, требуется ручная обработка.",
							cancellationToken)
							.ConfigureAwait(false);
						return;
					}

					await SendCreateAsync(unitOfWork, onlineOrder, current, transactionId, retryAttempt, cancellationToken)
						.ConfigureAwait(false);
					return;
				}

				if(MindboxOnlineOrderStateComparer.HasStatusChanges(snapshot, current))
				{
					var changedLines = MindboxOnlineOrderStateComparer.GetLinesWithChangedStatus(snapshot, current);
					var currentLines = (current?.Lines ?? new List<MindboxOnlineOrderStateLine>())
						.Where(line => line != null)
						.ToList();
					var updateAll = changedLines.Count == currentLines.Count
						&& currentLines.All(line => line.Status == current.Status);

					if(changedLines.Count == 0 && snapshot.Status == current.Status)
					{
						onlineOrder.MindboxSyncRequestedAt = null;
						onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
						onlineOrder.MindboxAttempts = 0;
						Save(unitOfWork, onlineOrder);
						await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
						return;
					}

					if(updateAll || changedLines.Count == 0)
					{
						await SendStatusAsync(
							unitOfWork,
							onlineOrder,
							snapshot,
							current,
							transactionId,
							retryAttempt,
							current.Status,
							true,
							cancellationToken)
							.ConfigureAwait(false);
					}
					else
					{
						await SendStatusAsync(
							unitOfWork,
							onlineOrder,
							snapshot,
							current,
							transactionId,
							retryAttempt,
							null,
							false,
							cancellationToken,
							changedLines)
							.ConfigureAwait(false);
					}

					return;
				}

				onlineOrder.MindboxSyncRequestedAt = null;
				onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
				onlineOrder.MindboxLastAttemptAt = now;
				onlineOrder.MindboxAttempts = 0;
				Save(unitOfWork, onlineOrder);
				await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
			}
		}

		private async Task SendCreateAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder onlineOrder,
			MindboxOnlineOrderState state,
			Guid transactionId,
			int retryAttempt,
			CancellationToken cancellationToken)
		{
			var counterpartyId = onlineOrder.CounterpartyId ?? onlineOrder.Counterparty?.Id ?? 0;

			if(counterpartyId <= 0)
			{
				await MarkDataErrorAsync(unitOfWork, onlineOrder, "Не найден контрагент", cancellationToken);
				return;
			}

			var result = await _loyaltyOrderService.CreateAsync(
				_stateBuilder.BuildCreateRequest(onlineOrder, state),
				onlineOrder.Id,
				onlineOrder.ExternalOrderId,
				counterpartyId,
				transactionId,
				cancellationToken).ConfigureAwait(false);

			var now = DateTime.UtcNow;

			if(result.Outcome == MindboxLoyaltyOrderOutcome.BonusesChanged)
			{
				await MarkDataErrorAsync(
					unitOfWork,
					onlineOrder,
					result.ErrorMessage,
					cancellationToken,
					result.HttpStatusCode,
					result.Status,
					result.ErrorId);
				return;
			}

			if(!result.IsSuccess)
			{
				var error = BuildError(result.HttpStatusCode, result.Status, result.ErrorMessage, result.ErrorId);

				if(IsTransient(result))
				{
					await HandleTransientAsync(
						unitOfWork,
						onlineOrder,
						result.HttpStatusCode,
						result.Status,
						error,
						retryAttempt,
						cancellationToken,
						result.ErrorId);
					return;
				}

				if(result.HttpStatusCode == 400)
				{
					await MarkDataErrorAsync(
						unitOfWork,
						onlineOrder,
						error,
						cancellationToken,
						result.HttpStatusCode,
						result.Status,
						result.ErrorId);
				}
				else
				{
					await MarkErrorAsync(unitOfWork, onlineOrder, result.HttpStatusCode, result.Status, error, cancellationToken);
				}

				return;
			}

			var bonusesWereConfirmed = onlineOrder.AreBonusesWrittenOffConfirmed;

			onlineOrder.MindboxOrderId = result.MindboxOrderId ?? onlineOrder.MindboxOrderId;
			onlineOrder.BonusesWrittenOff = result.BonusesWrittenOff;
			onlineOrder.BonusesToEarn = result.BonusesToEarn ?? state.BonusesToEarn;
			onlineOrder.BonusesAvailable = false;
			ApplyLineBonuses(onlineOrder, state);

			onlineOrder.MindboxSnapshot = SerializeSnapshot(state);
			onlineOrder.MindboxSnapshotUpdatedAt = now;
			onlineOrder.MindboxLastChangeAt = now;
			onlineOrder.MindboxTransactionId = transactionId;
			onlineOrder.MindboxSyncRequestedAt = null;
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
			ApplyAttempt(onlineOrder, now, result.HttpStatusCode, result.Status, null, result.ErrorId);
			onlineOrder.MindboxAttempts = 0;

			if(!bonusesWereConfirmed && onlineOrder.AreBonusesWrittenOffConfirmed)
			{
				MindboxOnlineOrderRegistrationPolicy.ApplyConfirmedBonusesToLinkedOrders(onlineOrder);
			}

			Save(unitOfWork, onlineOrder);
			await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

			_logger.LogInformation(
				"Онлайн-заказ сохранён в Mindbox: onlineOrderId={OnlineOrderId}, transactionId={TransactionId}, mindboxId={MindboxId}, bonusesWrittenOff={BonusesWrittenOff}, bonusesToEarn={BonusesToEarn}, httpCode={HttpCode}, status={Status}",
				onlineOrder.Id,
				transactionId,
				onlineOrder.MindboxOrderId,
				onlineOrder.BonusesWrittenOff,
				onlineOrder.BonusesToEarn,
				result.HttpStatusCode,
				result.Status);
		}

		private async Task SendStatusAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder onlineOrder,
			MindboxOnlineOrderState snapshot,
			MindboxOnlineOrderState current,
			Guid transactionId,
			int retryAttempt,
			MindboxOrderLineStatus? newStatus,
			bool updateAll,
			CancellationToken cancellationToken,
			IReadOnlyCollection<MindboxOnlineOrderStateLine> changedLinesOverride = null)
		{
			if(current is null)
			{
				throw new InvalidOperationException("Не передано текущее состояние онлайн-заказа Mindbox");
			}

			if(current.Lines is null)
			{
				current.Lines = new List<MindboxOnlineOrderStateLine>();
			}

			var changedLines = changedLinesOverride
				?? (updateAll
					? current.Lines
					: MindboxOnlineOrderStateComparer.GetLinesWithChangedStatus(snapshot, current));

			if(changedLines is null)
			{
				changedLines = Array.Empty<MindboxOnlineOrderStateLine>();
			}

			if(!updateAll && changedLines.Count == 0)
			{
				onlineOrder.MindboxSyncRequestedAt = null;
				onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
				onlineOrder.MindboxAttempts = 0;
				Save(unitOfWork, onlineOrder);
				await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
				return;
			}

			var request = _stateBuilder.BuildStatusRequest(
				onlineOrder, current, changedLines, newStatus, updateAll);
			var executionDateTimeUtc = DateTime.SpecifyKind(
				onlineOrder.MindboxLastChangeAt ?? DateTime.UtcNow,
				DateTimeKind.Utc);

			// Mindbox не должен получать изменение статуса раньше, чем заказ был создан.
			if(onlineOrder.MindboxSnapshotUpdatedAt.HasValue)
			{
				var snapshotUpdatedAtUtc = DateTime.SpecifyKind(
					onlineOrder.MindboxSnapshotUpdatedAt.Value,
					DateTimeKind.Utc);

				if(executionDateTimeUtc < snapshotUpdatedAtUtc)
				{
					executionDateTimeUtc = snapshotUpdatedAtUtc;
				}
			}

			if(onlineOrder.MindboxLastAttemptAt.HasValue)
			{
				var lastAttemptAtUtc = DateTime.SpecifyKind(
					onlineOrder.MindboxLastAttemptAt.Value,
					DateTimeKind.Utc);

				if(executionDateTimeUtc < lastAttemptAtUtc)
				{
					executionDateTimeUtc = lastAttemptAtUtc;
				}
			}

			request.ExecutionDateTimeUtc = executionDateTimeUtc;

			var result = await _client.UpdateOrderLinesStatusAsync(request, transactionId, cancellationToken)
				.ConfigureAwait(false);

			var now = DateTime.UtcNow;
			var isSuccess = IsSuccess(result)
				|| (newStatus == MindboxOrderLineStatus.Canceled
					&& await IsCanceledInMindboxAsync(onlineOrder, cancellationToken).ConfigureAwait(false));

			if(isSuccess)
			{
				var resultState = snapshot ?? current;
				ApplyStatuses(resultState, changedLines, newStatus, updateAll);
				resultState.Status = newStatus ?? current.Status;
				resultState.TotalPrice = current.TotalPrice;
				resultState.DeliveryCost = current.DeliveryCost;

				if(newStatus == MindboxOrderLineStatus.Canceled)
				{
					resultState.BonusesWrittenOff = 0;
					resultState.BonusesToEarn = 0;
					onlineOrder.BonusesWrittenOff = 0;
					onlineOrder.BonusesToEarn = 0;
					onlineOrder.BonusesAvailable = false;

					foreach(var item in onlineOrder.OnlineOrderItems)
					{
						item.BonusesWrittenOff = 0;
					}

					foreach(var line in resultState.Lines ?? Enumerable.Empty<MindboxOnlineOrderStateLine>())
					{
						line.BonusesWrittenOff = 0;
					}
				}

				onlineOrder.MindboxSnapshot = SerializeSnapshot(resultState);
				onlineOrder.MindboxSnapshotUpdatedAt = now;
				onlineOrder.MindboxLastChangeAt = now;
				onlineOrder.MindboxTransactionId = transactionId;
				onlineOrder.MindboxSyncRequestedAt = null;
				onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Sent;
				ApplyAttempt(onlineOrder, now, result.HttpStatusCode, result.Status, null, result.ErrorId);
				onlineOrder.MindboxAttempts = 0;
				Save(unitOfWork, onlineOrder);
				await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

				_logger.LogInformation(
					"Статус позиций онлайн-заказа изменён в Mindbox: onlineOrderId={OnlineOrderId}, transactionId={TransactionId}, status={Status}, httpCode={HttpCode}, mindboxStatus={Status}",
					onlineOrder.Id, transactionId, newStatus, result.HttpStatusCode, result.Status);
				return;
			}

			var error = BuildError(result.HttpStatusCode, result.Status, result.ErrorMessage, result.ErrorId);

			if(MindboxStatusParser.Parse<MindboxResponseStatus>(result.Status)
				== MindboxResponseStatus.PriceHasBeenChanged)
			{
				await MarkDataErrorAsync(
					unitOfWork,
					onlineOrder,
					error,
					cancellationToken,
					result.HttpStatusCode,
					result.Status,
					result.ErrorId);
				return;
			}

			if(IsTransient(result))
			{
				await HandleTransientAsync(
					unitOfWork,
					onlineOrder,
					result.HttpStatusCode,
					result.Status,
					error,
					retryAttempt,
					cancellationToken,
					result.ErrorId);
				return;
			}

			await MarkErrorAsync(unitOfWork, onlineOrder, result.HttpStatusCode, result.Status, error, cancellationToken);
		}

		private static void ApplyLineBonuses(OnlineOrder onlineOrder, MindboxOnlineOrderState state)
		{
			var lines = (state.Lines ?? new List<MindboxOnlineOrderStateLine>())
				.Where(line => line != null)
				.GroupBy(line => line.LineId ?? string.Empty, StringComparer.Ordinal)
				.ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

			foreach(var item in onlineOrder.OnlineOrderItems)
			{
				if(lines.TryGetValue(item.Id.ToString(), out var line))
				{
					item.BonusesWrittenOff = line.BonusesWrittenOff;
				}
			}
		}

		private static void ApplyStatuses(
			MindboxOnlineOrderState snapshot,
			IReadOnlyCollection<MindboxOnlineOrderStateLine> changedLines,
			MindboxOrderLineStatus? newStatus,
			bool updateAll)
		{
			if(snapshot?.Lines is null)
			{
				return;
			}

			var snapshotLines = snapshot.Lines
				.Where(line => line != null)
				.ToList();

			if(updateAll)
			{
				foreach(var line in snapshotLines)
				{
					if(newStatus.HasValue)
					{
						line.Status = newStatus.Value;
					}
				}

				return;
			}

			var safeChangedLines = (changedLines ?? Array.Empty<MindboxOnlineOrderStateLine>())
				.Where(line => line != null)
				.ToList();

			var ids = new HashSet<string>(
				safeChangedLines.Select(line => line.LineId ?? string.Empty),
				StringComparer.Ordinal);
			var statusesByLineId = safeChangedLines
				.GroupBy(line => line.LineId ?? string.Empty, StringComparer.Ordinal)
				.ToDictionary(
					group => group.Key,
					group => group.Last().Status,
					StringComparer.Ordinal);

			foreach(var line in snapshotLines.Where(line => ids.Contains(line.LineId ?? string.Empty)))
			{
				if(newStatus.HasValue)
				{
					line.Status = newStatus.Value;
				}
				else if(statusesByLineId.TryGetValue(line.LineId ?? string.Empty, out var lineStatus))
				{
					line.Status = lineStatus;
				}
			}
		}

		/// <summary>
		/// Проверяет, есть ли в составе заказа строки, отправленные в Mindbox до появления маппинга
		/// </summary>
		/// <remarks>
		/// Доставка и промонаборы не входят в строки заказа Mindbox, а строки разделённого заказа
		/// с распределением по позициям онлайн-заказа уже имеют связь с Mindbox через аллокации.
		/// Для остальных строк без lineId используется синтетический идентификатор o{OrderItem.Id},
		/// который может не совпасть с линией, созданной в Mindbox ранее.
		/// </remarks>
		private bool IsLegacyOrderWithoutLineMapping(OnlineOrder onlineOrder)
		{
			var items = onlineOrder.Orders?
				.Where(order => order != null)
				.SelectMany(order => order.OrderItems ?? Enumerable.Empty<OrderItem>())
				.Where(item => item != null)
				.Where(item => !IsDeliveryItem(item.Nomenclature?.Id))
				.Where(item => item.PromoSet == null)
				.ToList();

			if(items is null || items.Count == 0)
			{
				return false;
			}

			return items.All(item =>
				string.IsNullOrWhiteSpace(item.MindboxLineId)
				&& (item.MindboxAllocations is null
					|| !item.MindboxAllocations.Any(allocation => allocation != null)));
		}

		private bool IsDeliveryItem(int? nomenclatureId)
		{
			if(nomenclatureId is null)
			{
				return false;
			}

			return nomenclatureId == _nomenclatureSettings.PaidDeliveryNomenclatureId
				|| nomenclatureId == _nomenclatureSettings.FastDeliveryNomenclatureId
				|| _nomenclatureSettings.PaidDeliveriesNomenclaturesIds?.Contains(nomenclatureId.Value) == true;
		}

		private static bool IsSuccess(MindboxOperationResult result)
		{
			return result.IsSuccess
				|| MindboxStatusParser.Parse<MindboxResponseStatus>(result.Status) == MindboxResponseStatus.Success
				|| MindboxStatusParser.Parse<MindboxResponseStatus>(result.Status)
					== MindboxResponseStatus.TransactionAlreadyProcessed;
		}

		private async Task<bool> IsCanceledInMindboxAsync(
			OnlineOrder onlineOrder,
			CancellationToken cancellationToken)
		{
			var request = new MindboxGetOrderInfoRequest
			{
				Order = new MindboxGetOrderInfoRequestOrder
				{
					Ids = MindboxIdentifierBuilder.BuildOrderIds(_settings, onlineOrder.Id)
				}
			};

			var operation = await _client
				.GetOrderInfoAsync(request, cancellationToken)
				.ConfigureAwait(false);

			if(!operation.IsSuccess)
			{
				return false;
			}

			MindboxGetOrderInfoResponse response;

			try
			{
				response = JsonSerializer.Deserialize<MindboxGetOrderInfoResponse>(operation.RawResponse);
			}
			catch(JsonException)
			{
				return false;
			}

			if(response?.Order is null
				|| MindboxStatusParser.Parse<MindboxOrderProcessingStatus>(response.Order.ProcessingStatus)
					!= MindboxOrderProcessingStatus.Found
				|| response.Order.Lines is null
				|| response.Order.Lines.Count == 0)
			{
				return false;
			}

			return response.Order.Lines.All(line =>
			{
				if(line.Status?.Ids == null
					|| !line.Status.Ids.TryGetValue("externalId", out var statusValue))
				{
					return false;
				}

				var lineStatus = MindboxStatusParser.Parse<MindboxOrderLineStatus>(statusValue);
				return lineStatus == MindboxOrderLineStatus.Canceled
					|| lineStatus == MindboxOrderLineStatus.Returned;
			});
		}

		private static bool IsTransient(MindboxOperationResult result)
		{
			if(result.Outcome == MindboxSendOutcome.ConfigurationError
				|| result.Outcome == MindboxSendOutcome.Unauthorized
				|| result.Outcome == MindboxSendOutcome.NotFound
				|| result.Outcome == MindboxSendOutcome.ValidationError
				|| result.Outcome == MindboxSendOutcome.ProtocolError)
			{
				return false;
			}

			return result.Outcome == MindboxSendOutcome.TransientError || IsTransientHttp(result.HttpStatusCode);
		}

		private static bool IsTransient(MindboxLoyaltyOrderResult result)
		{
			return result.Outcome == MindboxLoyaltyOrderOutcome.ServiceUnavailable
				&& IsTransientHttp(result.HttpStatusCode);
		}

		private static bool IsTransientHttp(int httpStatusCode)
		{
			return httpStatusCode == 0 || httpStatusCode == 429 || httpStatusCode >= 500;
		}

		private async Task HandleTransientAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder onlineOrder,
			int httpStatusCode,
			string status,
			string error,
			int retryAttempt,
			CancellationToken cancellationToken,
			string errorId = null)
		{
			if(retryAttempt >= MindboxOnlineOrderSyncRetryPolicy.MaxShortRetries)
			{
				await MarkErrorAsync(
					unitOfWork,
					onlineOrder,
					httpStatusCode,
					status,
					error,
					cancellationToken,
					errorId)
					.ConfigureAwait(false);
				return;
			}

			await MarkTransientAsync(
				unitOfWork,
				onlineOrder,
				httpStatusCode,
				status,
				error,
				cancellationToken,
				errorId)
				.ConfigureAwait(false);

			throw new MindboxTransientException(error);
		}

		private async Task MarkTransientAsync(
			IUnitOfWork unitOfWork, OnlineOrder onlineOrder, int httpStatusCode, string status,
			string error, CancellationToken cancellationToken, string errorId = null)
		{
			var now = DateTime.UtcNow;
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Queued;
			onlineOrder.MindboxSyncRequestedAt = now;
			ApplyAttempt(onlineOrder, now, httpStatusCode, status, error, errorId);
			Save(unitOfWork, onlineOrder);
			await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
			_logger.LogWarning("Временная ошибка Mindbox: onlineOrderId={OnlineOrderId}, error={Error}", onlineOrder.Id, error);
		}

		private async Task MarkDataErrorAsync(
			IUnitOfWork unitOfWork,
			OnlineOrder onlineOrder,
			string error,
			CancellationToken cancellationToken,
			int? httpStatusCode = null,
			string status = null,
			string errorId = null)
		{
			var now = DateTime.UtcNow;
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.DataError;
			onlineOrder.MindboxSyncRequestedAt = null;
			ApplyAttempt(
				onlineOrder,
				now,
				httpStatusCode ?? 0,
				status,
				error,
				errorId);
			Save(unitOfWork, onlineOrder);
			await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
			_logger.LogError("Ошибка данных Mindbox: onlineOrderId={OnlineOrderId}, error={Error}", onlineOrder.Id, error);
		}

		private async Task MarkErrorAsync(
			IUnitOfWork unitOfWork, OnlineOrder onlineOrder, int httpStatusCode, string status,
			string error, CancellationToken cancellationToken, string errorId = null)
		{
			var now = DateTime.UtcNow;
			onlineOrder.MindboxStatus = MindboxCounterpartyOutboxStatus.Error;
			onlineOrder.MindboxSyncRequestedAt = null;
			ApplyAttempt(onlineOrder, now, httpStatusCode, status, error, errorId);
			Save(unitOfWork, onlineOrder);
			await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
			_logger.LogError("Ошибка синхронизации Mindbox: onlineOrderId={OnlineOrderId}, error={Error}", onlineOrder.Id, error);
		}

		private static void ApplyAttempt(
			OnlineOrder onlineOrder, DateTime now, int httpStatusCode, string status, string error, string errorId)
		{
			onlineOrder.MindboxLastAttemptAt = now;
			onlineOrder.MindboxAttempts++;
			onlineOrder.MindboxLastHttpStatusCode = httpStatusCode;
			onlineOrder.MindboxLastStatus = status;
			onlineOrder.MindboxLastError = Truncate(error, 2000);
			onlineOrder.MindboxLastErrorId = errorId;
		}

		private static string BuildError(int httpCode, string status, string error, string errorId)
		{
			var parts = new List<string>();
			if(httpCode != 0) parts.Add($"httpCode={httpCode}");
			if(!string.IsNullOrWhiteSpace(status)) parts.Add($"status={status}");
			if(!string.IsNullOrWhiteSpace(error)) parts.Add(error);
			if(!string.IsNullOrWhiteSpace(errorId)) parts.Add($"errorId={errorId}");
			return Truncate(string.Join("; ", parts), 2000);
		}

		private static string Truncate(string value, int max)
		{
			return string.IsNullOrEmpty(value) || value.Length <= max ? value : value.Substring(0, max);
		}

		private static MindboxOnlineOrderState DeserializeSnapshot(string snapshot)
		{
			if(string.IsNullOrWhiteSpace(snapshot)) return null;

			try
			{
				return JsonSerializer.Deserialize<MindboxOnlineOrderState>(snapshot);
			}
			catch(JsonException)
			{
				return null;
			}
		}

		private static string SerializeSnapshot(MindboxOnlineOrderState state)
		{
			return JsonSerializer.Serialize(state);
		}

		private static void Save(IUnitOfWork unitOfWork, OnlineOrder onlineOrder)
		{
			unitOfWork.Save(onlineOrder);
		}
	}
}
