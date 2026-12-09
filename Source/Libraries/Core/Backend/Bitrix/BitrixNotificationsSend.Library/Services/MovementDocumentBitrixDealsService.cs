using BitrixNotificationsSend.Client;
using BitrixNotificationsSend.Contracts.Dto;
using BitrixNotificationsSend.Library.Services.Batches;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Settings.Notifications;

namespace BitrixNotificationsSend.Library.Services
{
	/// <inheritdoc/>
	public class MovementDocumentBitrixDealsService : IMovementDocumentBitrixDealsService
	{
		private const string _interruptedAttemptError = "Попытка прервана до сохранения результата";
		private const string _invalidResponseError = "Ответ Битрикс24 не содержит действительного id сделки";
		private const string _operatingLimitError = "OPERATION_TIME_LIMIT: Команда не выполнена из-за операционного лимита Битрикс24";

		private readonly ILogger<MovementDocumentBitrixDealsService> _logger;
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IGenericRepository<MovementDocumentBitrixDeal> _dealRepository;
		private readonly IMovementDocumentBitrixDealsClient _bitrixDealsClient;
		private readonly IBitrixBatchesSendService _bitrixBatchesSendService;
		private readonly IBitrixNotificationsSendSettings _bitrixNotificationsSendSettings;

		/// <summary>
		/// Создание сервиса сделок по перемещениям
		/// </summary>
		/// <param name="logger">Логгер</param>
		/// <param name="unitOfWorkFactory">Фабрика UnitOfWork</param>
		/// <param name="dealRepository">Репозиторий записей на создание сделок по перемещениям</param>
		/// <param name="bitrixDealsClient">Клиент сделок по документам перемещения в Битрикс24</param>
		/// <param name="bitrixBatchesSendService">Сервис пакетной отправки команд в Битрикс24</param>
		/// <param name="bitrixNotificationsSendSettings">Настройки отправки уведомлений в Битрикс24</param>
		public MovementDocumentBitrixDealsService(
			ILogger<MovementDocumentBitrixDealsService> logger,
			IUnitOfWorkFactory unitOfWorkFactory,
			IGenericRepository<MovementDocumentBitrixDeal> dealRepository,
			IMovementDocumentBitrixDealsClient bitrixDealsClient,
			IBitrixBatchesSendService bitrixBatchesSendService,
			IBitrixNotificationsSendSettings bitrixNotificationsSendSettings)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_dealRepository = dealRepository ?? throw new ArgumentNullException(nameof(dealRepository));
			_bitrixDealsClient = bitrixDealsClient ?? throw new ArgumentNullException(nameof(bitrixDealsClient));
			_bitrixBatchesSendService = bitrixBatchesSendService ?? throw new ArgumentNullException(nameof(bitrixBatchesSendService));
			_bitrixNotificationsSendSettings = bitrixNotificationsSendSettings
				?? throw new ArgumentNullException(nameof(bitrixNotificationsSendSettings));
		}

		/// <inheritdoc/>
		public async Task SendNotCreatedDeals(CancellationToken cancellationToken)
		{
			await FailInterruptedDeals(cancellationToken);

			var entityTypeId = _bitrixNotificationsSendSettings.MovementDocumentDealsEntityTypeId;
			var categoryId = _bitrixNotificationsSendSettings.MovementDocumentDealsCategoryId;
			var stageId = _bitrixNotificationsSendSettings.MovementDocumentDealsStageId;

			var capturedDeals = await CaptureNotCreatedDeals(cancellationToken);

			if(capturedDeals.Count == 0)
			{
				_logger.LogInformation("Нет записей для создания сделок по перемещениям в Битрикс24");
				return;
			}

			var dealDtos = capturedDeals
				.Select(x => CreateDealDto(x, entityTypeId, categoryId, stageId))
				.ToList();

			_logger.LogInformation(
				"Начало создания сделок по перемещениям в Битрикс24. Количество сделок: {DealsCount}",
				dealDtos.Count);

			var batchErrorsByDealId = new Dictionary<int, string>();
			var isCreatedDealsSaveFailed = false;
			var createdDealsCount = 0;

			var sendResult = await _bitrixBatchesSendService.SendAll(
				dealDtos,
				dealDto => dealDto.DealCommandKey,
				async (batchDeals, batchCancellationToken) =>
				{
					var batchResult = await _bitrixDealsClient.SendMovementDocumentDeals(batchDeals, batchCancellationToken);

					if(batchResult.IsFailure)
					{
						foreach(var batchDeal in batchDeals)
						{
							batchErrorsByDealId[batchDeal.MovementDocumentBitrixDealId] = batchResult.Errors.First().Message;
						}
					}

					return batchResult;
				},
				async (succeededDeals, createdDealIdsByCommandKey, batchCancellationToken) =>
				{
					try
					{
						createdDealsCount += await MarkDealsCreated(succeededDeals, createdDealIdsByCommandKey, batchCancellationToken);
					}
					catch
					{
						isCreatedDealsSaveFailed = true;
						throw;
					}
				},
				cancellationToken);

			if(isCreatedDealsSaveFailed)
			{
				throw new InvalidOperationException("Не удалось сохранить созданные сделки по перемещениям");
			}

			var commandErrorsByCommandKey = sendResult.Errors
				.GroupBy(x => x.CommandKey)
				.ToDictionary(x => x.Key, x => x.First());

			var operatingLimitFailedDealIds = new HashSet<int>(sendResult.OperatingLimitFailedItems
				.Select(x => x.MovementDocumentBitrixDealId));

			var errorsByDealId = dealDtos.ToDictionary(
				x => x.MovementDocumentBitrixDealId,
				x => GetDealError(x, batchErrorsByDealId, commandErrorsByCommandKey, operatingLimitFailedDealIds));

			await SaveDealErrors(errorsByDealId, CancellationToken.None);

			_logger.LogInformation(
				"Успешно создано {SuccessfulDealsCount} сделок по перемещениям из запланированных {PlannedDealsCount}",
				createdDealsCount,
				dealDtos.Count);
		}

		private async Task FailInterruptedDeals(CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(
				$"Сервис {nameof(MovementDocumentBitrixDealsService)}. Завершение прерванных попыток создания сделок по перемещениям"))
			{
				var interruptedDeals = _dealRepository
					.Get(uow, x => x.Status == MovementDocumentBitrixRequestStatus.DealNotCreated && x.LastUpdateDate != null)
					.ToList();

				if(interruptedDeals.Count == 0)
				{
					return;
				}

				var now = DateTime.UtcNow;

				foreach(var deal in interruptedDeals)
				{
					deal.Status = MovementDocumentBitrixRequestStatus.DealCreationFailed;
					deal.LastError = _interruptedAttemptError;
					deal.LastUpdateDate = now;

					await uow.SaveAsync(deal, cancellationToken: cancellationToken);
				}

				await uow.CommitAsync(cancellationToken);

				_logger.LogWarning(
					"Попытки создания сделок по перемещениям прерваны до сохранения результата. Количество записей: {InterruptedDealsCount}",
					interruptedDeals.Count);
			}
		}

		private async Task<IReadOnlyList<MovementDocumentBitrixDeal>> CaptureNotCreatedDeals(CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(
				$"Сервис {nameof(MovementDocumentBitrixDealsService)}. Захват не созданных сделок по перемещениям"))
			{
				var notCreatedDeals = _dealRepository
					.Get(uow, x => x.Status == MovementDocumentBitrixRequestStatus.DealNotCreated && x.LastUpdateDate == null)
					.OrderBy(x => x.Id)
					.ToList();

				if(notCreatedDeals.Count == 0)
				{
					return notCreatedDeals;
				}

				var movementDocumentIds = notCreatedDeals
					.Select(x => x.MovementDocumentId)
					.Distinct()
					.ToArray();

				// Первая запись перемещения - уже начатая или завершённая, иначе с наименьшим id
				var firstDealIdsByMovementDocumentId = _dealRepository
					.Get(uow, x => movementDocumentIds.Contains(x.MovementDocumentId)
						&& x.Status != MovementDocumentBitrixRequestStatus.Duplicate)
					.GroupBy(x => x.MovementDocumentId)
					.ToDictionary(
						x => x.Key,
						x => x
							.OrderBy(deal => deal.Status == MovementDocumentBitrixRequestStatus.DealNotCreated && deal.LastUpdateDate == null)
							.ThenBy(deal => deal.Id)
							.First()
							.Id);

				var now = DateTime.UtcNow;
				var capturedDeals = new List<MovementDocumentBitrixDeal>();

				foreach(var deal in notCreatedDeals)
				{
					if(firstDealIdsByMovementDocumentId[deal.MovementDocumentId] != deal.Id)
					{
						deal.Status = MovementDocumentBitrixRequestStatus.Duplicate;
						deal.BitrixItemId = null;
						deal.LastError = null;
					}
					else
					{
						capturedDeals.Add(deal);
					}

					deal.LastUpdateDate = now;

					await uow.SaveAsync(deal, cancellationToken: cancellationToken);
				}

				await uow.CommitAsync(cancellationToken);

				_logger.LogInformation(
					"Захвачено {CapturedDealsCount} записей для создания сделок по перемещениям, дублей {DuplicateDealsCount}",
					capturedDeals.Count,
					notCreatedDeals.Count - capturedDeals.Count);

				return capturedDeals;
			}
		}

		private async Task<int> MarkDealsCreated(
			IReadOnlyList<MovementDocumentDealDto> succeededDeals,
			IDictionary<string, long> createdDealIdsByCommandKey,
			CancellationToken cancellationToken)
		{
			var createdDealIdsByDealId = succeededDeals
				.Where(x => createdDealIdsByCommandKey.TryGetValue(x.DealCommandKey, out var bitrixDealId) && bitrixDealId > 0)
				.ToDictionary(x => x.MovementDocumentBitrixDealId, x => createdDealIdsByCommandKey[x.DealCommandKey]);

			if(createdDealIdsByDealId.Count == 0)
			{
				return 0;
			}

			var dealIds = createdDealIdsByDealId.Keys.ToArray();

			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(
				$"Сервис {nameof(MovementDocumentBitrixDealsService)}. Сохранение созданных сделок по перемещениям"))
			{
				var deals = _dealRepository
					.Get(uow, x => dealIds.Contains(x.Id) && x.Status == MovementDocumentBitrixRequestStatus.DealNotCreated)
					.ToList();

				var now = DateTime.UtcNow;

				foreach(var deal in deals)
				{
					deal.Status = MovementDocumentBitrixRequestStatus.DealCreated;
					deal.BitrixItemId = createdDealIdsByDealId[deal.Id];
					deal.LastError = null;
					deal.LastUpdateDate = now;

					await uow.SaveAsync(deal, cancellationToken: cancellationToken);
				}

				await uow.CommitAsync(cancellationToken);

				return deals.Count;
			}
		}

		private async Task SaveDealErrors(IDictionary<int, string> errorsByDealId, CancellationToken cancellationToken)
		{
			if(errorsByDealId.Count == 0)
			{
				return;
			}

			var dealIds = errorsByDealId.Keys.ToArray();

			using(var uow = _unitOfWorkFactory.CreateWithoutRoot(
				$"Сервис {nameof(MovementDocumentBitrixDealsService)}. Сохранение ошибок сделок по перемещениям"))
			{
				var deals = _dealRepository
					.Get(uow, x => dealIds.Contains(x.Id) && x.Status == MovementDocumentBitrixRequestStatus.DealNotCreated)
					.ToList();

				var now = DateTime.UtcNow;

				foreach(var deal in deals)
				{
					deal.Status = MovementDocumentBitrixRequestStatus.DealCreationFailed;
					deal.LastError = errorsByDealId[deal.Id];
					deal.LastUpdateDate = now;

					await uow.SaveAsync(deal, cancellationToken: cancellationToken);
				}

				await uow.CommitAsync(cancellationToken);
			}
		}

		private static MovementDocumentDealDto CreateDealDto(
			MovementDocumentBitrixDeal deal,
			int entityTypeId,
			int categoryId,
			string stageId) =>
			new MovementDocumentDealDto
			{
				EntityTypeId = entityTypeId,
				CategoryId = categoryId,
				StageId = stageId,
				MovementDocumentId = deal.MovementDocumentId,
				MovementDocumentBitrixDealId = deal.Id
			};

		private static string GetDealError(
			MovementDocumentDealDto dealDto,
			IDictionary<int, string> batchErrorsByDealId,
			IDictionary<string, BitrixBatchItemError> commandErrorsByCommandKey,
			ISet<int> operatingLimitFailedDealIds)
		{
			if(batchErrorsByDealId.TryGetValue(dealDto.MovementDocumentBitrixDealId, out var batchError))
			{
				return batchError;
			}

			if(commandErrorsByCommandKey.TryGetValue(dealDto.DealCommandKey, out var commandError))
			{
				return string.IsNullOrWhiteSpace(commandError.ErrorCode)
					? commandError.Message
					: $"{commandError.ErrorCode}: {commandError.Message}";
			}

			if(operatingLimitFailedDealIds.Contains(dealDto.MovementDocumentBitrixDealId))
			{
				return _operatingLimitError;
			}

			return _invalidResponseError;
		}
	}
}
