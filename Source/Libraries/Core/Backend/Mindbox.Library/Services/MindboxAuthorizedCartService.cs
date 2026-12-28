using Microsoft.Extensions.Logging;
using Mindbox.Library.Contracts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Settings.Database.Mindbox;

namespace Mindbox.Library.Services
{
	/// <inheritdoc />
	public sealed class MindboxAuthorizedCartService : IMindboxAuthorizedCartService
	{
		private const string BonusPointsLocation = "order/bonusPoints";

		private readonly IMindboxClient _client;
		private readonly IMindboxSettings _settings;
		private readonly IMindboxBonusCircuitBreaker _circuitBreaker;
		private readonly IMindboxAlertSender _alertSender;
		private readonly ILogger<MindboxAuthorizedCartService> _logger;

		public MindboxAuthorizedCartService(
			IMindboxClient client,
			IMindboxSettings settings,
			IMindboxBonusCircuitBreaker circuitBreaker,
			IMindboxAlertSender alertSender,
			ILogger<MindboxAuthorizedCartService> logger)
		{
			_client = client ?? throw new ArgumentNullException(nameof(client));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_circuitBreaker = circuitBreaker ?? throw new ArgumentNullException(nameof(circuitBreaker));
			_alertSender = alertSender ?? throw new ArgumentNullException(nameof(alertSender));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <inheritdoc />
		public async Task<MindboxAuthorizedCartResult> CalculateAsync(
			MindboxAuthorizedCartRequest request,
			int erpCounterpartyId,
			Guid externalOrderId,
			CancellationToken cancellationToken)
		{
			if(request is null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			var requestedAmount = GetRequestedAmount(request);

			if(_circuitBreaker.IsPaused(DateTime.UtcNow))
			{
				_logger.LogWarning(
					"CalculateAuthorizedCart на паузе до {PausedUntil}: erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
					_circuitBreaker.PausedUntil,
					erpCounterpartyId,
					externalOrderId);

				return MindboxAuthorizedCartResult.Failure("Mindbox на паузе");
			}

			if(!_circuitBreaker.TryBeginCall(DateTime.UtcNow, out var isTrial))
			{
				_logger.LogWarning(
					"CalculateAuthorizedCart пропущен из-за паузы или пробного вызова: erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
					erpCounterpartyId,
					externalOrderId);

				return MindboxAuthorizedCartResult.Failure("Mindbox на паузе");
			}

			var callStarted = true;

			try
			{
			var operation = await _client.CalculateAuthorizedCartAsync(request, cancellationToken);

			if(operation.Outcome == MindboxSendOutcome.ValidationError
				&& IsBonusAmountValidationError(operation.RawResponse))
			{
				_logger.LogWarning(
					"CalculateAuthorizedCart отклонил сумму списания, повтор с amount=0: erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}, requested={Requested}, httpCode={HttpCode}, status={Status}, errorId={ErrorId}, durationMs={DurationMs}",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					operation.HttpStatusCode,
					operation.Status,
					operation.ErrorId,
					operation.DurationMs);

				var retryRequest = CreateRequestWithoutBonusPoints(request);
				operation = await _client.CalculateAuthorizedCartAsync(retryRequest, cancellationToken);
			}

			if(!operation.IsSuccess)
			{
				return await HandleFailureAsync(
					operation,
					erpCounterpartyId,
					externalOrderId,
					requestedAmount);
			}

			var result = ParseResponse(
				operation,
				request,
				erpCounterpartyId,
				externalOrderId,
				requestedAmount);

			if(!result.IsSuccess)
			{
				_circuitBreaker.RegisterFailure(DateTime.UtcNow, false, result.ErrorMessage);
			}
			else
			{
				_circuitBreaker.RegisterSuccess();
			}

			_logger.LogInformation(
				"CalculateAuthorizedCart: erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}, requested={Requested}, applied={Applied}, httpCode={HttpCode}, status={Status}, processingStatus={ProcessingStatus}, errorId={ErrorId}, durationMs={DurationMs}, outcome={Outcome}",
				erpCounterpartyId,
				externalOrderId,
				requestedAmount,
				result.BonusesWrittenOff,
				result.HttpStatusCode,
				result.Status,
				result.ProcessingStatus,
				result.ErrorId,
				result.DurationMs,
				result.Outcome);

			return result;
			}
			finally
			{
				if(callStarted)
				{
					_circuitBreaker.AbortTrial(isTrial);
				}
			}
		}

		private static MindboxAuthorizedCartRequest CreateRequestWithoutBonusPoints(
			MindboxAuthorizedCartRequest request)
		{
			if(request?.Order is null)
			{
				return request;
			}

			return new MindboxAuthorizedCartRequest
			{
				Customer = request.Customer,
				Order = new MindboxAuthorizedCartOrder
				{
					DeliveryCost = request.Order.DeliveryCost,
					Lines = request.Order.Lines,
					BonusPoints = (request.Order.BonusPoints ?? new List<MindboxAuthorizedCartBonusPoint>())
						.Select(bonusPoint => new MindboxAuthorizedCartBonusPoint
						{
							Amount = 0,
							BalanceType = bonusPoint?.BalanceType
						})
						.ToList()
				}
			};
		}

		private MindboxAuthorizedCartResult ParseResponse(
			MindboxOperationResult operation,
			MindboxAuthorizedCartRequest request,
			int erpCounterpartyId,
			Guid externalOrderId,
			int requestedAmount)
		{
			if(string.IsNullOrWhiteSpace(operation.RawResponse))
			{
				return FailParse(
					operation,
					"Mindbox вернул пустой ответ CalculateAuthorizedCart",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount);
			}

			_logger.LogDebug(
				"CalculateAuthorizedCart response parsed: erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
				erpCounterpartyId,
				externalOrderId);

			MindboxAuthorizedCartResponse response;

			try
			{
				response = JsonSerializer.Deserialize<MindboxAuthorizedCartResponse>(operation.RawResponse);
			}
			catch(JsonException ex)
			{
				return FailParse(
					operation,
					$"Не удалось разобрать ответ CalculateAuthorizedCart: {ex.Message}",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount);
			}

			if(response?.Order is null)
			{
				return FailParse(
					operation,
					"В ответе CalculateAuthorizedCart нет order",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount);
			}

			if(MindboxStatusParser.Parse<MindboxResponseStatus>(response.Status) != MindboxResponseStatus.Success)
			{
				return FailParse(
					operation,
					$"Статус CalculateAuthorizedCart: {response.Status}",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			if(MindboxStatusParser.Parse<MindboxOrderProcessingStatus>(response.Order.ProcessingStatus)
				!= MindboxOrderProcessingStatus.Calculated)
			{
				_logger.LogWarning(
					"CalculateAuthorizedCart: processingStatus={ProcessingStatus}, erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
					response.Order.ProcessingStatus,
					erpCounterpartyId,
					externalOrderId);

				return MindboxAuthorizedCartResult.Failure(
					$"Статус обработки заказа CalculateAuthorizedCart: {response.Order.ProcessingStatus}",
					operation.HttpStatusCode,
					response.Status,
					response.Order.ProcessingStatus,
					operation.ErrorId,
					operation.Outcome,
					operation.DurationMs);
			}

			var bonusInfo = response.Order.TotalBonusPointsInfo
				?? ResolveBonusInfo(response.Order.BonusPointsInfoPerBalanceType);

			if(bonusInfo is null)
			{
				return FailParse(
					operation,
					"В ответе CalculateAuthorizedCart нет totalBonusPointsInfo",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			if(!string.IsNullOrWhiteSpace(bonusInfo.Status)
				&& MindboxStatusParser.Parse<MindboxResponseStatus>(bonusInfo.Status)
					!= MindboxResponseStatus.Success)
			{
				return FailParse(
					operation,
					$"Статус бонусов CalculateAuthorizedCart: {bonusInfo.Status}",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			if(response.Order.Lines is null)
			{
				return FailParse(
					operation,
					"В ответе CalculateAuthorizedCart нет lines",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			var duplicateLine = response.Order.Lines
				.Where(line => line != null)
				.GroupBy(line => line.LineNumber)
				.FirstOrDefault(group => group.Count() > 1);

			if(duplicateLine != null)
			{
				return FailParse(
					operation,
					$"В ответе CalculateAuthorizedCart несколько строк с lineNumber={duplicateLine.Key}",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			var linesByNumber = response.Order.Lines
				.Where(line => line != null)
				.GroupBy(line => line.LineNumber)
				.ToDictionary(group => group.Key, group => group.Single());

			var bonusesByLineNumber = new Dictionary<int, int>();
			var rawLinesSum = 0m;

			foreach(var requestLine in request.Order?.Lines ?? new List<MindboxAuthorizedCartLine>())
			{
				if(!linesByNumber.TryGetValue(requestLine.LineNumber, out var responseLine))
				{
					_logger.LogError(
						"CalculateAuthorizedCart: в ответе нет строки lineNumber={LineNumber}, erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
						requestLine.LineNumber,
						erpCounterpartyId,
						externalOrderId);

					return FailParse(
						operation,
						$"В ответе нет строки {requestLine.LineNumber}",
						erpCounterpartyId,
						externalOrderId,
						requestedAmount,
						response.Status,
						response.Order.ProcessingStatus);
				}

				var spentBonusPoints = 0m;

				foreach(var promotion in responseLine.AppliedPromotions ?? new List<MindboxAppliedPromotion>())
				{
					if(promotion is null)
					{
						continue;
					}

					var promotionType = MindboxStatusParser.Parse<MindboxAppliedPromotionType>(promotion.Type);

					if(promotionType == MindboxAppliedPromotionType.SpentBonusPoints)
					{
						spentBonusPoints += promotion.SpentBonusPointsAmount ?? promotion.Amount;
					}
					else if(promotionType == MindboxAppliedPromotionType.Discount)
					{
						_logger.LogWarning(
							"CalculateAuthorizedCart: скидочная акция в позиции проигнорирована, lineNumber={LineNumber}, erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
							responseLine.LineNumber,
							erpCounterpartyId,
							externalOrderId);
					}
				}

				rawLinesSum += spentBonusPoints;
				bonusesByLineNumber[responseLine.LineNumber] = ConvertToBonusPoints(spentBonusPoints);
			}

			var spentAmount = ConvertToBonusPoints(bonusInfo.SpentAmountForCurrentOrder);

			if(Math.Abs(rawLinesSum - bonusInfo.SpentAmountForCurrentOrder) > 0.0001m)
			{
				_logger.LogError(
					"CalculateAuthorizedCart: сумма списания по позициям {LinesSum} не равна spentAmountForCurrentOrder {SpentAmount}, erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
					rawLinesSum,
					bonusInfo.SpentAmountForCurrentOrder,
					erpCounterpartyId,
					externalOrderId);

				return FailParse(
					operation,
					"Сумма списания по позициям не равна spentAmountForCurrentOrder",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			var roundedLinesSum = bonusesByLineNumber.Values.Sum();

			if(roundedLinesSum != spentAmount)
			{
				_logger.LogWarning(
					"CalculateAuthorizedCart: округлённая сумма списания по строкам {LinesSum} отличается от итоговой {SpentAmount}, erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}",
					roundedLinesSum,
					spentAmount,
					erpCounterpartyId,
					externalOrderId);
			}

			var bonusesToEarn = GetEarnedAmount(
				response.Order.BonusPointsChanges,
				out var hasAmbiguousBalances);

			if(hasAmbiguousBalances)
			{
				return FailParse(
					operation,
					"Не удалось однозначно определить балльный счёт в ответе Mindbox",
					erpCounterpartyId,
					externalOrderId,
					requestedAmount,
					response.Status,
					response.Order.ProcessingStatus);
			}

			return MindboxAuthorizedCartResult.Success(
				bonusInfo.Balance is null
					? (int?)null
					: ConvertToBonusPoints(bonusInfo.Balance.Available),
				ConvertToBonusPoints(bonusInfo.AvailableAmountForCurrentOrder),
				spentAmount,
				bonusesToEarn,
				bonusesByLineNumber,
				operation.HttpStatusCode,
				response.Status,
				response.Order.ProcessingStatus,
				operation.ErrorId,
				operation.DurationMs);
		}

		private MindboxAuthorizedCartResult FailParse(
			MindboxOperationResult operation,
			string message,
			int erpCounterpartyId,
			Guid externalOrderId,
			int requestedAmount,
			string status = null,
			string processingStatus = null)
		{
			_logger.LogError(
				"CalculateAuthorizedCart: {Message}, erpCounterpartyId={ErpCounterpartyId}, externalOrderId={ExternalOrderId}, requested={Requested}, httpCode={HttpCode}, status={Status}, processingStatus={ProcessingStatus}, errorId={ErrorId}, durationMs={DurationMs}",
				message,
				erpCounterpartyId,
				externalOrderId,
				requestedAmount,
				operation.HttpStatusCode,
				status ?? operation.Status,
				processingStatus,
				operation.ErrorId,
				operation.DurationMs);

			return MindboxAuthorizedCartResult.Failure(
				message,
				operation.HttpStatusCode,
				status ?? operation.Status,
				processingStatus,
				operation.ErrorId,
				operation.Outcome,
				operation.DurationMs);
		}

		private async Task<MindboxAuthorizedCartResult> HandleFailureAsync(
			MindboxOperationResult operation,
			int erpCounterpartyId,
			Guid externalOrderId,
			int requestedAmount)
		{
			var details = string.Format(
				CultureInfo.InvariantCulture,
				"erpCounterpartyId={0}, externalOrderId={1}, requested={2}, httpCode={3}, status={4}, errorId={5}, durationMs={6}, outcome={7}",
				erpCounterpartyId,
				externalOrderId,
				requestedAmount,
				operation.HttpStatusCode,
				operation.Status,
				operation.ErrorId,
				operation.DurationMs,
				operation.Outcome);

			switch(operation.Outcome)
			{
				case MindboxSendOutcome.ValidationError:
					_logger.LogError("CalculateAuthorizedCart: ошибка в данных ERP. {Details}", details);
					await SendAlertAsync("Mindbox CalculateAuthorizedCart: ошибка данных запроса", cancellationToken: CancellationToken.None);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, false, null);
					break;
				case MindboxSendOutcome.ProtocolError:
					_logger.LogError("CalculateAuthorizedCart: ошибка запроса. {Details}", details);
					await SendAlertAsync("Mindbox CalculateAuthorizedCart: ошибка запроса (400)", CancellationToken.None);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, false, null);
					break;
				case MindboxSendOutcome.NotFound:
					_logger.LogError("CalculateAuthorizedCart: операция не найдена. {Details}", details);
					await SendAlertAsync("Mindbox CalculateAuthorizedCart: операция не найдена (404)", CancellationToken.None);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, false, null);
					break;
				case MindboxSendOutcome.Unauthorized:
					_logger.LogError("CalculateAuthorizedCart: неверный секретный ключ или нет доступа. {Details}", details);
					await SendAlertAsync("Mindbox CalculateAuthorizedCart: неверный секретный ключ (401/403)", CancellationToken.None);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, false, null);
					break;
				case MindboxSendOutcome.ConfigurationError:
					_logger.LogError("CalculateAuthorizedCart: неверная конфигурация контура. {Details}", details);
					await SendAlertAsync("Mindbox CalculateAuthorizedCart: неверная конфигурация контура", CancellationToken.None);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, true, "ConfigurationError");
					break;
				case MindboxSendOutcome.RateLimited:
					_logger.LogError("CalculateAuthorizedCart: превышен лимит вызовов. {Details}", details);
					await SendAlertAsync("Mindbox CalculateAuthorizedCart: превышен лимит вызовов (429)", CancellationToken.None);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, true, "RateLimited");
					break;
				case MindboxSendOutcome.TransientError:
					_logger.LogWarning("CalculateAuthorizedCart: временная ошибка. {Details}", details);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, true, operation.Status ?? "TransientError");
					break;
				default:
					_logger.LogError("CalculateAuthorizedCart: неизвестная ошибка. {Details}", details);
					_circuitBreaker.RegisterFailure(DateTime.UtcNow, false, null);
					break;
			}

			return MindboxAuthorizedCartResult.Failure(
				operation.ErrorMessage,
				operation.HttpStatusCode,
				operation.Status,
				null,
				operation.ErrorId,
				operation.Outcome,
				operation.DurationMs);
		}

		private async Task SendAlertAsync(string message, CancellationToken cancellationToken)
		{
			try
			{
				await _alertSender.AlertAsync(message, cancellationToken);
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

			if(response?.ValidationMessages is null)
			{
				return false;
			}

			return response.ValidationMessages.Any(message =>
			{
				if(message?.Location is null)
				{
					return false;
				}

				var normalizedLocation = message.Location
					.Replace('.', '/')
					.TrimStart('/');

				return normalizedLocation.IndexOf(BonusPointsLocation, StringComparison.OrdinalIgnoreCase) >= 0;
			});
		}

		private static int GetRequestedAmount(MindboxAuthorizedCartRequest request)
		{
			return request.Order?.BonusPoints != null && request.Order.BonusPoints.Count > 0
				? request.Order.BonusPoints[0].Amount
				: 0;
		}

		private MindboxAuthorizedCartTotalBonusPointsInfo ResolveBonusInfo(
			IEnumerable<MindboxAuthorizedCartTotalBonusPointsInfo> bonusInfos)
		{
			var infos = bonusInfos?.Where(info => info != null).ToList();

			if(infos is null || infos.Count == 0)
			{
				return null;
			}

			var balanceSystemName = _settings.BonusBalanceSystemName;

			if(!string.IsNullOrWhiteSpace(balanceSystemName))
			{
				var matchingInfo = infos.FirstOrDefault(info =>
					info.BalanceType?.Ids != null
					&& info.BalanceType.Ids.TryGetValue("systemName", out var systemName)
					&& string.Equals(systemName, balanceSystemName, StringComparison.Ordinal));

				if(matchingInfo != null)
				{
					return matchingInfo;
				}

				return null;
			}

			return infos.Count == 1 ? infos[0] : null;
		}

		private int GetEarnedAmount(
			IEnumerable<MindboxAuthorizedCartBonusPointsChange> changes,
			out bool hasAmbiguousBalances)
		{
			hasAmbiguousBalances = false;
			var changesList = changes?
				.Where(change => change != null)
				.ToList() ?? new List<MindboxAuthorizedCartBonusPointsChange>();

			if(changesList.Count == 0)
			{
				return 0;
			}

			var balanceSystemName = _settings.BonusBalanceSystemName;

			if(string.IsNullOrWhiteSpace(balanceSystemName))
			{
				if(changesList.Count == 1)
				{
					return ConvertToBonusPoints(changesList[0].EarnedAmount);
				}

				hasAmbiguousBalances = true;

				_logger.LogWarning(
					"CalculateAuthorizedCart: в ответе несколько балльных счетов ({Count}), но Mindbox.BonusBalanceSystemName не настроен",
					changesList.Count);

				return 0;
			}

			var matching = changesList
				.Where(change =>
					change.BalanceType?.Ids != null
					&& change.BalanceType.Ids.TryGetValue("systemName", out var systemName)
					&& string.Equals(systemName, balanceSystemName, StringComparison.Ordinal))
				.ToList();

			if(matching.Count == 1)
			{
				return ConvertToBonusPoints(matching[0].EarnedAmount);
			}

			hasAmbiguousBalances = true;

			_logger.LogWarning(
				matching.Count == 0
					? "CalculateAuthorizedCart: среди {Count} балльных счетов не найден настроенный {BalanceSystemName}"
					: "CalculateAuthorizedCart: в ответе несколько балльных счетов ({Count}) с настроенным именем {BalanceSystemName}",
				matching.Count == 0 ? changesList.Count : matching.Count,
				balanceSystemName);

			return 0;
		}

		private static int ConvertToBonusPoints(decimal amount)
		{
			return (int)Math.Round(amount, MidpointRounding.AwayFromZero);
		}
	}
}
