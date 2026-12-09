using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Edo.Contracts.Messages.Events;
using Edo.Receipt;
using EdoNotifications.Application.Factories;
using EdoNotifications.Contracts;
using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModulKassa;
using NHibernate;
using Notifications.Infrastructure;
using QS.DomainModel.UoW;
using TransactionalOutbox.MassTransit;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Edo.NotificationSettings;

namespace Edo.Receipt.Sender
{
	/// <summary>
	/// <inheritdoc/>
	/// </summary>
	public class ReceiptQueueNotificationService : IReceiptQueueNotificationService
	{
		private static readonly FiscalDocumentStatus[] _inProgressStatuses =
		{
			FiscalDocumentStatus.Queued,
			FiscalDocumentStatus.Pending,
			FiscalDocumentStatus.WaitForCallback
		};

		private static readonly FiscalDocumentStatus[] _failedStatuses =
		{
			FiscalDocumentStatus.Failed,
			FiscalDocumentStatus.SendError
		};

		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IEdoRepository _edoRepository;
		private readonly IEdoNotificationMessageFactory _messageFactory;
		private readonly INotificationPublisher<EdoNotificationMessage> _publisher;
		private readonly IOptionsSnapshot<ReceiptQueueNotificationOptions> _options;
		private readonly ILogger<ReceiptQueueNotificationService> _logger;
		private readonly CashboxClientProvider _cashboxClientProvider;
		// UoW создаётся из фабрики на каждый чек, поэтому событие пишется в его транзакцию явно
		private readonly IUnitOfWorkOutbox<IBus> _outbox;

		/// <summary>
		/// Конструктор.
		/// </summary>
		/// <param name="unitOfWorkFactory">Фабрика единиц работы</param>
		/// <param name="edoRepository">Репозиторий ЭДО</param>
		/// <param name="messageFactory">Фабрика уведомлений</param>
		/// <param name="publisher">Публикация через outbox</param>
		/// <param name="options">Интервалы уведомлений</param>
		/// <param name="logger">Журнал событий</param>
		/// <param name="cashboxClientProvider">Клиенты МодульКассы</param>
		/// <param name="outbox">Outbox основной шины</param>
		public ReceiptQueueNotificationService(
			IUnitOfWorkFactory unitOfWorkFactory,
			IEdoRepository edoRepository,
			IEdoNotificationMessageFactory messageFactory,
			INotificationPublisher<EdoNotificationMessage> publisher,
			IOptionsSnapshot<ReceiptQueueNotificationOptions> options,
			ILogger<ReceiptQueueNotificationService> logger,
			CashboxClientProvider cashboxClientProvider,
			IUnitOfWorkOutbox<IBus> outbox)
		{
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
			_messageFactory = messageFactory ?? throw new ArgumentNullException(nameof(messageFactory));
			_publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_cashboxClientProvider = cashboxClientProvider ?? throw new ArgumentNullException(nameof(cashboxClientProvider));
			_outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
		}

		/// <summary>
		/// <inheritdoc/>
		/// </summary>
		public async Task ProcessAsync(DateTime now, CancellationToken cancellationToken)
		{
			var options = _options.Value;
			var statusChangedBefore = now - options.MinQueueAge;
			var statusChangedNotBefore = now.AddDays(-options.LookbackDays);

			IReadOnlyDictionary<int, string> checkErrorsByDocId;
			Exception syncException = null;

			try
			{
				checkErrorsByDocId = await SyncInProgressStatusesAsync(
					now,
					options.MinQueueAge,
					statusChangedBefore,
					statusChangedNotBefore,
					cancellationToken);
			}
			catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Ошибка на этапе актуализации статусов чеков в МодульКассе; попытка отправки сводки по данным БД будет продолжена");
				syncException = ex;
				checkErrorsByDocId = new Dictionary<int, string>();
			}

			await SendCumulativeSummaryAsync(
				statusChangedBefore,
				statusChangedNotBefore,
				checkErrorsByDocId,
				cancellationToken);

			// Повторно пробрасываем ошибку синхронизации уже после отправки сводки (с сохранением исходного StackTrace),
			// чтобы мониторинг и логи зафиксировали сбой прогона, но уведомление по данным БД всё равно ушло
			if(syncException != null)
			{
				ExceptionDispatchInfo.Capture(syncException).Throw();
			}
		}

		private async Task<Dictionary<int, string>> SyncInProgressStatusesAsync(
			DateTime now,
			TimeSpan minQueueAge,
			DateTime statusChangedBefore,
			DateTime statusChangedNotBefore,
			CancellationToken cancellationToken)
		{
			IList<int> syncDocumentIds;
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot())
			{
				syncDocumentIds = await _edoRepository.GetFiscalDocumentIdsForQueueStatusSync(
					uow,
					_inProgressStatuses,
					statusChangedBefore,
					statusChangedNotBefore,
					cancellationToken);
			}

			_logger.LogDebug(
				"Чеков в незавершённых статусах дольше {MinQueueAge} для проверки статуса: {DocumentCount}",
				minQueueAge,
				syncDocumentIds.Count);

			var checkErrorsByDocId = new Dictionary<int, string>();

			foreach(var documentId in syncDocumentIds)
			{
				cancellationToken.ThrowIfCancellationRequested();

				try
				{
					await SyncSingleDocumentStatusAsync(
						documentId,
						now,
						statusChangedBefore,
						statusChangedNotBefore,
						checkErrorsByDocId,
						cancellationToken);
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				catch(StaleObjectStateException ex)
				{
					_logger.LogWarning(
						ex,
						"Чек {FiscalDocumentId} был изменён параллельным процессом, обновление пропущено",
						documentId);
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Не удалось актуализировать статус чека {FiscalDocumentId}", documentId);
					checkErrorsByDocId[documentId] = exception.Message;
				}
			}

			return checkErrorsByDocId;
		}

		private async Task SyncSingleDocumentStatusAsync(
			int documentId,
			DateTime now,
			DateTime statusChangedBefore,
			DateTime statusChangedNotBefore,
			IDictionary<int, string> checkErrorsByDocId,
			CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot())
			{
				var document = uow.GetById<EdoFiscalDocument>(documentId);
				if(document == null || !_inProgressStatuses.Contains(document.Status))
				{
					return;
				}

				var task = document.ReceiptEdoTask;
				if(task == null || task.Status == EdoTaskStatus.Completed || task.Status == EdoTaskStatus.Cancelled)
				{
					return;
				}

				if(!document.StatusChangeTime.HasValue)
				{
					_logger.LogDebug("Чек {FiscalDocumentId} в очереди без времени смены статуса. Проверка по времени создания", documentId);
				}

				var effectiveTime = document.StatusChangeTime ?? document.CreationTime;
				if(effectiveTime >= statusChangedBefore || effectiveTime < statusChangedNotBefore)
				{
					return;
				}

				if(!task.CashboxId.HasValue)
				{
					_logger.LogWarning("Для задачи ЭДО {EdoTaskId} не указана касса. Проверка статуса пропущена", task.Id);
					checkErrorsByDocId[documentId] = "в задаче ЭДО не указана касса";

					return;
				}

				var cashbox = _cashboxClientProvider.GetCashboxForStatusCheck(task.CashboxId.Value);
				var result = await cashbox.CheckFiscalDocument(document.DocumentGuid.ToString(), cancellationToken);
				if(result.SendStatus == ModulKassa.DTO.SendStatus.Error || result.FiscalDocumentInfo == null)
				{
					_logger.LogWarning(
						"Не удалось проверить состояние чека {FiscalDocumentId}: {ErrorMessage}",
						documentId,
						result.ErrorMessage);
					checkErrorsByDocId[documentId] = string.IsNullOrWhiteSpace(result.ErrorMessage)
						? "не удалось получить статус в кассе"
						: result.ErrorMessage;

					return;
				}

				var currentState = result.FiscalDocumentInfo;
				var status = ReceiptConverters.ConvertFiscalDocumentStatus(currentState.Status);

				if(status == FiscalDocumentStatus.Printed || status == FiscalDocumentStatus.Completed)
				{
					if(currentState.FiscalInfo == null)
					{
						_logger.LogWarning("Для завершённого чека {FiscalDocumentId} касса не вернула фискальные данные", documentId);
						checkErrorsByDocId[documentId] = "касса вернула завершённый статус без фискальных данных";

						return;
					}

					ReceiptFiscalDocumentUpdater.UpdateFiscalDocument(document, currentState);
					document.FailureMessage = currentState.FailureInfo?.Message;
					await uow.SaveAsync(document, cancellationToken: cancellationToken);

					if(task.Status != EdoTaskStatus.Completed
						&& document.Stage == FiscalDocumentStage.Completed
						&& task.FiscalDocuments.All(x =>
							x.Stage == FiscalDocumentStage.Completed
							&& (x.Status == FiscalDocumentStatus.Printed || x.Status == FiscalDocumentStatus.Completed)))
					{
						await _outbox.GetPublishEndpoint(uow).Publish(
							new ReceiptCompleteEvent { ReceiptEdoTaskId = task.Id },
							cancellationToken);
					}

					await uow.CommitAsync(cancellationToken);
					_logger.LogInformation("Обновлён чек {FiscalDocumentId}, статус {FiscalStatus}", documentId, document.Status);
					return;
				}

				var failureMessage = currentState.FailureInfo?.Message;
				if(status != document.Status || !string.Equals(document.FailureMessage, failureMessage, StringComparison.Ordinal))
				{
					document.Status = status;
					document.StatusChangeTime = DateTime.TryParse(currentState.TimeStatusChangedString, out var parsedTime)
						? parsedTime
						: now;
					document.FailureMessage = failureMessage;
					await uow.SaveAsync(document, cancellationToken: cancellationToken);
					await uow.CommitAsync(cancellationToken);
					_logger.LogInformation("Обновлён чек {FiscalDocumentId}, статус {FiscalStatus}", documentId, document.Status);
				}
			}
		}

		private async Task SendCumulativeSummaryAsync(
			DateTime statusChangedBefore,
			DateTime statusChangedNotBefore,
			IReadOnlyDictionary<int, string> checkErrorsByDocId,
			CancellationToken cancellationToken)
		{
			using(var uow = _unitOfWorkFactory.CreateWithoutRoot())
			{
				var rawNodes = await _edoRepository.GetProblematicFiscalDocumentsForQueueSummary(
					uow,
					_inProgressStatuses,
					_failedStatuses,
					statusChangedBefore,
					statusChangedNotBefore,
					cancellationToken);

				if(rawNodes == null || rawNodes.Count == 0)
				{
					_logger.LogDebug("Актуальных проблемных чеков для сводного уведомления не найдено");

					return;
				}

				var stalledDocuments = rawNodes
					.Where(x => _inProgressStatuses.Contains(x.Status))
					.OrderBy(x => x.StatusChangeTime ?? x.CreationTime)
					.ThenBy(x => x.DocumentId)
					.ToList();

				var failedDocuments = rawNodes
					.Where(x => _failedStatuses.Contains(x.Status))
					.OrderBy(x => x.StatusChangeTime ?? x.CreationTime)
					.ThenBy(x => x.DocumentId)
					.ToList();

				if(stalledDocuments.Count == 0 && failedDocuments.Count == 0)
				{
					_logger.LogDebug("Актуальных проблемных чеков для сводного уведомления не найдено");
					return;
				}

				var totalCount = stalledDocuments.Count + failedDocuments.Count;
				var summaryText = ReceiptQueueSummaryMessageBuilder.Build(
					stalledDocuments,
					failedDocuments,
					checkErrorsByDocId,
					_cashboxClientProvider.TryGetRetailPointName);

				var message = _messageFactory.Create<ReceiptQueueStalledEdoNotificationSetting>(
					("Message", summaryText));

				var published = await _publisher.TryPublishAsync(uow, message, cancellationToken);

				if(!published)
				{
					_logger.LogDebug(
						"Сводное уведомление по {TotalCount} проблемным чекам не опубликовано (отключено, нет настройки или запрещены дубликаты)",
						totalCount);
					return;
				}

				await uow.CommitAsync(cancellationToken);

				_logger.LogInformation(
					"Зарегистрировано сводное уведомление по {TotalCount} проблемным чекам (в очереди: {StalledCount}, с ошибкой: {FailedCount})",
					totalCount,
					stalledDocuments.Count,
					failedDocuments.Count);
			}
		}
	}
}
