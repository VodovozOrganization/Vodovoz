using Microsoft.Extensions.Logging;
using Mindbox.Library.Contracts;
using Mindbox.Library.Mapping;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Settings.Database.Mindbox;

namespace Mindbox.Library.Services
{
	/// <inheritdoc />
	public sealed class MindboxAuthorizedLoyaltyOrderService : IMindboxAuthorizedLoyaltyOrderService
	{
		private const string BonusPointsLocation = "order/bonusPoints";

		private readonly IMindboxClient _client;
		private readonly IMindboxSettings _settings;
		private readonly IMindboxAlertSender _alertSender;
		private readonly ILogger<MindboxAuthorizedLoyaltyOrderService> _logger;

		public MindboxAuthorizedLoyaltyOrderService(
			IMindboxClient client,
			IMindboxSettings settings,
			IMindboxAlertSender alertSender,
			ILogger<MindboxAuthorizedLoyaltyOrderService> logger)
		{
			_client = client ?? throw new ArgumentNullException(nameof(client));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_alertSender = alertSender ?? throw new ArgumentNullException(nameof(alertSender));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <inheritdoc />
		public async Task<MindboxLoyaltyOrderResult> CreateAsync(
			MindboxLoyaltyOrderRequest request,
			int onlineOrderId,
			Guid externalOrderId,
			int erpCounterpartyId,
			Guid transactionId,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var requestedAmount = request.Order?.BonusPoints?.FirstOrDefault()?.Amount ?? 0;
			var operation = await _client
				.CreateAuthorizedLoyaltyOrderAsync(request, transactionId, cancellationToken)
				.ConfigureAwait(false);

			var details = string.Format(
				"onlineOrderId={0}, externalOrderId={1}, erpCounterpartyId={2}, transactionId={3}, requested={4}, httpCode={5}, status={6}, processingStatus={7}, errorId={8}, durationMs={9}, outcome={10}",
				onlineOrderId,
				externalOrderId,
				erpCounterpartyId,
				transactionId,
				requestedAmount,
				operation.HttpStatusCode,
				operation.Status,
				null,
				operation.ErrorId,
				operation.DurationMs,
				operation.Outcome);

			if(operation.Outcome == MindboxSendOutcome.ValidationError)
			{
				if(IsBonusAmountValidationError(operation.RawResponse))
				{
					_logger.LogWarning("CreateAuthorizedLoyaltyOrder: бонусы изменились. {Details}", details);

					return MindboxLoyaltyOrderResult.Failure(
						MindboxLoyaltyOrderOutcome.BonusesChanged,
						operation.ErrorMessage,
						operation.HttpStatusCode,
						operation.Status,
						null,
						operation.ErrorId,
						operation.DurationMs);
				}

				_logger.LogError("CreateAuthorizedLoyaltyOrder: ошибка данных. {Details}", details);

				await SendAlertAsync("Mindbox CreateAuthorizedLoyaltyOrder: ошибка данных запроса", cancellationToken)
					.ConfigureAwait(false);

				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					operation.ErrorMessage,
					operation.HttpStatusCode,
					operation.Status,
					null,
					operation.ErrorId,
					operation.DurationMs);
			}

			if(!operation.IsSuccess)
			{
				_logger.LogError("CreateAuthorizedLoyaltyOrder: ошибка. {Details}", details);

				var isConfigurationError = operation.Outcome == MindboxSendOutcome.ConfigurationError;

				if(!isConfigurationError)
				{
					await SendAlertAsync(
						$"Mindbox CreateAuthorizedLoyaltyOrder: ошибка, HTTP {operation.HttpStatusCode}, status {operation.Status}",
						cancellationToken)
						.ConfigureAwait(false);
				}

				return MindboxLoyaltyOrderResult.Failure(
					MapFailureOutcome(operation.Outcome),
					operation.ErrorMessage,
					operation.HttpStatusCode,
					operation.Status,
					null,
					operation.ErrorId,
					operation.DurationMs);
			}

			if(MindboxStatusParser.Parse<MindboxResponseStatus>(operation.Status)
				== MindboxResponseStatus.TransactionAlreadyProcessed)
			{
				_logger.LogInformation("CreateAuthorizedLoyaltyOrder: транзакция уже обработана. {Details}", details);

				return await ResolveTransactionAlreadyProcessedAsync(
					onlineOrderId,
					requestedAmount,
					operation,
					cancellationToken).ConfigureAwait(false);
			}

			MindboxLoyaltyOrderResponse response;

			try
			{
				response = JsonSerializer.Deserialize<MindboxLoyaltyOrderResponse>(operation.RawResponse);
			}
			catch(JsonException ex)
			{
				_logger.LogError(ex, "CreateAuthorizedLoyaltyOrder: не удалось разобрать ответ. {Details}", details);

				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					ex.Message,
					operation.HttpStatusCode,
					operation.Status,
					null,
					operation.ErrorId,
					operation.DurationMs);
			}

			if(response?.Order is null)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					"В ответе CreateAuthorizedLoyaltyOrder нет order",
					operation.HttpStatusCode,
					response?.Status,
					null,
					operation.ErrorId,
					operation.DurationMs);
			}

			if(MindboxStatusParser.Parse<MindboxResponseStatus>(response.Status) != MindboxResponseStatus.Success)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					$"Статус CreateAuthorizedLoyaltyOrder: {response.Status}",
					operation.HttpStatusCode,
					response.Status,
					response.Order.ProcessingStatus,
					operation.ErrorId,
					operation.DurationMs);
			}

			if(MindboxStatusParser.Parse<MindboxOrderProcessingStatus>(response.Order.ProcessingStatus)
				== MindboxOrderProcessingStatus.PriceHasBeenChanged)
			{
				_logger.LogWarning("CreateAuthorizedLoyaltyOrder: цена изменилась. {Details}", details);

				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.BonusesChanged,
					"PriceHasBeenChanged",
					operation.HttpStatusCode,
					operation.Status,
					response.Order.ProcessingStatus,
					operation.ErrorId,
					operation.DurationMs,
					response.Order.Ids?.MindboxId);
			}

			var processingStatus = MindboxStatusParser.Parse<MindboxOrderProcessingStatus>(
				response.Order.ProcessingStatus);

			if(processingStatus != MindboxOrderProcessingStatus.Created
				&& processingStatus != MindboxOrderProcessingStatus.Processed
				&& processingStatus != MindboxOrderProcessingStatus.Updated)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					$"Неожиданный processingStatus: {response.Order.ProcessingStatus}",
					operation.HttpStatusCode,
					operation.Status,
					response.Order.ProcessingStatus,
					operation.ErrorId,
					operation.DurationMs);
			}

			var changes = GetBonusChanges(response.Order.BonusPointsChanges);

			if(changes.Count == 0 && requestedAmount == 0)
			{
				_logger.LogInformation(
					"CreateAuthorizedLoyaltyOrder: заказ создан без списания бонусов. {Details}",
					details);

				return MindboxLoyaltyOrderResult.Success(
					response.Order.Ids?.MindboxId,
					0,
					null,
					operation.HttpStatusCode,
					response.Status,
					response.Order.ProcessingStatus,
					operation.ErrorId,
					operation.DurationMs);
			}

			var spentAmount = changes.Sum(change => Math.Abs(ToBonusPoints(change.SpentAmount)));
			var earnedAmount = changes.Sum(change => ToBonusPoints(change.EarnedAmount));

			if(spentAmount != requestedAmount)
			{
				_logger.LogWarning(
					"CreateAuthorizedLoyaltyOrder: списано {Spent}, запрошено {Requested}. {Details}",
					spentAmount,
					requestedAmount,
					details);

				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.BonusesChanged,
					"Сумма списания не совпала с запрошенной",
					operation.HttpStatusCode,
					response.Status,
					response.Order.ProcessingStatus,
					operation.ErrorId,
					operation.DurationMs,
					response.Order.Ids?.MindboxId);
			}

			_logger.LogInformation(
				"CreateAuthorizedLoyaltyOrder: успех. onlineOrderId={OnlineOrderId}, externalOrderId={ExternalOrderId}, transactionId={TransactionId}, spent={Spent}, earned={Earned}, mindboxId={MindboxId}, httpCode={HttpCode}, status={Status}, processingStatus={ProcessingStatus}, errorId={ErrorId}, durationMs={DurationMs}",
				onlineOrderId,
				externalOrderId,
				transactionId,
				spentAmount,
				earnedAmount,
				response.Order.Ids?.MindboxId,
				operation.HttpStatusCode,
				response.Status,
				response.Order.ProcessingStatus,
				operation.ErrorId,
				operation.DurationMs);

			return MindboxLoyaltyOrderResult.Success(
				response.Order.Ids?.MindboxId,
				spentAmount,
				ToBonusPoints(earnedAmount),
				operation.HttpStatusCode,
				response.Status,
				response.Order.ProcessingStatus,
				operation.ErrorId,
				operation.DurationMs);
		}

		/// <inheritdoc />
		public async Task<MindboxOperationResult> CancelAsync(
			int onlineOrderId,
			Guid transactionId,
			CancellationToken cancellationToken)
		{
			if(onlineOrderId <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(onlineOrderId));
			}

			var request = new MindboxOrderLinesStatusRequest
			{
				ExecutionDateTimeUtc = DateTime.UtcNow,
				OrderLinesStatus = "Canceled",
				Order = new MindboxOrderLinesStatusOrder
				{
					Ids = MindboxIdentifierBuilder.BuildOrderIds(_settings, onlineOrderId)
				}
			};

			var operation = await _client
				.UpdateOrderLinesStatusAsync(request, transactionId, cancellationToken)
				.ConfigureAwait(false);

			_logger.LogInformation(
				"CancelAuthorizedLoyaltyOrder: onlineOrderId={OnlineOrderId}, transactionId={TransactionId}, httpCode={HttpCode}, status={Status}, outcome={Outcome}, errorId={ErrorId}, durationMs={DurationMs}",
				onlineOrderId,
				transactionId,
				operation.HttpStatusCode,
				operation.Status,
				operation.Outcome,
				operation.ErrorId,
				operation.DurationMs);

			return operation;
		}

		private async Task<MindboxLoyaltyOrderResult> ResolveTransactionAlreadyProcessedAsync(
			int onlineOrderId,
			int requestedAmount,
			MindboxOperationResult operation,
			CancellationToken cancellationToken)
		{
			var request = new MindboxGetOrderInfoRequest
			{
				Order = new MindboxGetOrderInfoRequestOrder
				{
					Ids = MindboxIdentifierBuilder.BuildOrderIds(_settings, onlineOrderId)
				}
			};

			var orderInfoOperation = await _client
				.GetOrderInfoAsync(request, cancellationToken)
				.ConfigureAwait(false);

			if(!orderInfoOperation.IsSuccess)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MapFailureOutcome(orderInfoOperation.Outcome),
					$"Не удалось получить данные уже обработанного заказа: {orderInfoOperation.ErrorMessage}",
					orderInfoOperation.HttpStatusCode,
					orderInfoOperation.Status,
					null,
					orderInfoOperation.ErrorId,
					orderInfoOperation.DurationMs);
			}

			MindboxGetOrderInfoResponse response;

			try
			{
				response = JsonSerializer.Deserialize<MindboxGetOrderInfoResponse>(orderInfoOperation.RawResponse);
			}
			catch(JsonException ex)
			{
				_logger.LogError(
					ex,
					"Не удалось разобрать GetOrderInfo для уже обработанного онлайн-заказа {OnlineOrderId}",
					onlineOrderId);

				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					ex.Message,
					orderInfoOperation.HttpStatusCode,
					orderInfoOperation.Status,
					null,
					orderInfoOperation.ErrorId,
					orderInfoOperation.DurationMs);
			}

			if(response?.Order is null
				|| MindboxStatusParser.Parse<MindboxOrderProcessingStatus>(response.Order.ProcessingStatus)
					!= MindboxOrderProcessingStatus.Found)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ServiceUnavailable,
					"Не удалось найти уже обработанный заказ в Mindbox",
					orderInfoOperation.HttpStatusCode,
					response?.Status,
					response?.Order?.ProcessingStatus,
					orderInfoOperation.ErrorId,
					orderInfoOperation.DurationMs);
			}

			var hasAmbiguousBalances = false;
			var bonusInfo = GetBonusInfo(
				response.Order.BonusPointsInfoPerBalanceType,
				out hasAmbiguousBalances);

			if(hasAmbiguousBalances)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.ProtocolError,
					"Не удалось однозначно определить балльный счёт в ответе Mindbox",
					orderInfoOperation.HttpStatusCode,
					response.Status,
					response.Order.ProcessingStatus,
					orderInfoOperation.ErrorId,
					orderInfoOperation.DurationMs);
			}

			var spentAmount = bonusInfo is null ? 0 : ToBonusPoints(bonusInfo.SpentAmount);
			var earnedAmount = bonusInfo is null ? (int?)null : ToBonusPoints(bonusInfo.EarnedAmount);

			if(spentAmount != requestedAmount)
			{
				return MindboxLoyaltyOrderResult.Failure(
					MindboxLoyaltyOrderOutcome.BonusesChanged,
					"Сумма списания не совпала с запрошенной",
					orderInfoOperation.HttpStatusCode,
					response.Status,
					response.Order.ProcessingStatus,
					orderInfoOperation.ErrorId,
					orderInfoOperation.DurationMs,
					response.Order.Ids?.MindboxId);
			}

			return MindboxLoyaltyOrderResult.Success(
				response.Order.Ids?.MindboxId,
				spentAmount,
				earnedAmount,
				orderInfoOperation.HttpStatusCode,
				response.Status,
				response.Order.ProcessingStatus,
				orderInfoOperation.ErrorId,
				orderInfoOperation.DurationMs);
		}

		private static MindboxLoyaltyOrderOutcome MapFailureOutcome(MindboxSendOutcome outcome)
		{
			switch(outcome)
			{
				case MindboxSendOutcome.ConfigurationError:
					return MindboxLoyaltyOrderOutcome.ConfigurationError;
				case MindboxSendOutcome.Unauthorized:
					return MindboxLoyaltyOrderOutcome.Unauthorized;
				case MindboxSendOutcome.NotFound:
					return MindboxLoyaltyOrderOutcome.NotFound;
				case MindboxSendOutcome.ProtocolError:
				case MindboxSendOutcome.ValidationError:
					return MindboxLoyaltyOrderOutcome.ProtocolError;
				default:
					return MindboxLoyaltyOrderOutcome.ServiceUnavailable;
			}
		}

		private MindboxGetOrderInfoBonusInfo GetBonusInfo(
			IEnumerable<MindboxGetOrderInfoBonusInfo> infos,
			out bool hasAmbiguousBalances)
		{
			hasAmbiguousBalances = false;

			var list = infos?
				.Where(info => info != null)
				.ToList() ?? new List<MindboxGetOrderInfoBonusInfo>();

			if(list.Count == 0)
			{
				return null;
			}

			var balanceSystemName = _settings.BonusBalanceSystemName;

			if(!string.IsNullOrWhiteSpace(balanceSystemName))
			{
				var matched = list.FirstOrDefault(info =>
					info.BalanceType?.Ids != null
					&& info.BalanceType.Ids.TryGetValue("systemName", out var systemName)
					&& string.Equals(systemName, balanceSystemName, StringComparison.Ordinal));

				if(matched != null)
				{
					return matched;
				}

				hasAmbiguousBalances = true;

				_logger.LogWarning(
					"GetOrderInfo Mindbox: среди {Count} балльных счетов не найден настроенный {BalanceSystemName}",
					list.Count,
					balanceSystemName);

				return null;
			}

			if(list.Count == 1)
			{
				return list[0];
			}

			hasAmbiguousBalances = true;

			_logger.LogWarning(
				"GetOrderInfo Mindbox: в ответе несколько балльных счетов ({Count}), но Mindbox.BonusBalanceSystemName не настроен",
				list.Count);

			return null;
		}

		private List<MindboxAuthorizedCartBonusPointsChange> GetBonusChanges(
			IEnumerable<MindboxAuthorizedCartBonusPointsChange> changes)
		{
			var list = changes?
				.Where(change => change != null)
				.ToList() ?? new List<MindboxAuthorizedCartBonusPointsChange>();

			if(list.Count == 0)
			{
				return list;
			}

			var balanceSystemName = _settings.BonusBalanceSystemName;

			if(!string.IsNullOrWhiteSpace(balanceSystemName))
			{
				var matching = list
					.Where(change =>
						change.BalanceType?.Ids != null
						&& change.BalanceType.Ids.TryGetValue("systemName", out var systemName)
						&& string.Equals(systemName, balanceSystemName, StringComparison.Ordinal))
					.ToList();

				if(matching.Count > 0)
				{
					return matching;
				}

				return new List<MindboxAuthorizedCartBonusPointsChange>();
			}

			return list.Count == 1
				? list
				: new List<MindboxAuthorizedCartBonusPointsChange>();
		}

		private async Task SendAlertAsync(string message, CancellationToken cancellationToken)
		{
			try
			{
				await _alertSender.AlertAsync(message, cancellationToken).ConfigureAwait(false);
			}
			catch(Exception ex)
			{
				_logger.LogError(ex, "Не удалось отправить алерт Mindbox: {Message}", message);
			}
		}

		private static bool IsBonusAmountValidationError(string rawResponse)
		{
			if(string.IsNullOrWhiteSpace(rawResponse))
			{
				return false;
			}

			MindboxResponse response;

			try
			{
				response = JsonSerializer.Deserialize<MindboxResponse>(rawResponse);
			}
			catch(JsonException)
			{
				return false;
			}

			return response?.ValidationMessages?.Any(message =>
			{
				if(message?.Location is null)
				{
					return false;
				}

				var location = message.Location.Replace('.', '/').TrimStart('/');

				return location.IndexOf(BonusPointsLocation, StringComparison.OrdinalIgnoreCase) >= 0;
			}) == true;
		}

		private static int ToBonusPoints(decimal value)
		{
			return (int)Math.Round(value, MidpointRounding.AwayFromZero);
		}
	}
}
