using Edo.Common.Services;
using Edo.Contracts.Messages.Events;
using Edo.Problem.Routine.Options;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Problem.Routine.Services
{
	/// <summary>
	/// Сервис обработки проблем с отправкой фискальных документов в ЭДО
	/// </summary>
	public class FiscalDocumentSendErrorProblemService
	{
		private const string _expiredTaskCancellationReason =
			"Автоматическая отмена: истёк срок повторной отправки фискального документа с ошибкой";

		private static readonly EdoTaskStatus[] _inactiveTaskStatuses =
		{
			EdoTaskStatus.Cancelled,
			EdoTaskStatus.Completed,
			EdoTaskStatus.InCancellation
		};

		private static readonly FiscalDocumentStatus[] _sentOrCompletedFiscalDocumentStatuses =
		{
			FiscalDocumentStatus.Queued,
			FiscalDocumentStatus.Pending,
			FiscalDocumentStatus.Printed,
			FiscalDocumentStatus.WaitForCallback,
			FiscalDocumentStatus.Completed
		};

		private readonly ILogger<FiscalDocumentSendErrorProblemService> _logger;
		private readonly IUnitOfWork _unitOfWork;
		private readonly IOptionsMonitor<FiscalDocumentSendErrorProblemWorkerOptions> _options;
		private readonly IEdoRepository _edoRepository;
		private readonly IPublishEndpoint _publishEndpoint;
		private readonly IServiceScopeFactory _serviceScopeFactory;

		public FiscalDocumentSendErrorProblemService(
			ILogger<FiscalDocumentSendErrorProblemService> logger,
			IUnitOfWork unitOfWork,
			IOptionsMonitor<FiscalDocumentSendErrorProblemWorkerOptions> options,
			IEdoRepository edoRepository,
			IPublishEndpoint publishEndpoint,
			IServiceScopeFactory serviceScopeFactory)
		{
			_logger = logger ?? throw new System.ArgumentNullException(nameof(logger));
			_unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
		}

		private DateTime _resendPeriodStart => DateTime.Today - _options.CurrentValue.ProblemTimeout;

		/// <summary>
		/// Обработчик фискальных документов с проблемой отправки в ЭДО
		/// </summary>
		/// <param name="cancellationToken">Токен отмены операции</param>
		/// <returns></returns>
		public async Task ProcessProblemFiscalDocuments(CancellationToken cancellationToken)
		{
			// Фиксируем границу периода до выполнения запросов, чтобы переход через полночь не изменил её между выборками
			var resendPeriodStart = _resendPeriodStart;

			var tasksIds =
				await _edoRepository.GetSendErrorFiscalDocumentsEdoTasksIds(_unitOfWork, resendPeriodStart, cancellationToken);

			await TryResendFiscalDocuments(tasksIds, cancellationToken);

			await CancelExpiredProblemTasks(resendPeriodStart, tasksIds, cancellationToken);
		}

		private async Task CancelExpiredProblemTasks(
			DateTime resendPeriodStart,
			IList<int> activeResendTaskIds,
			CancellationToken cancellationToken)
		{
			var expiredTaskIds = await _edoRepository.GetExpiredSendErrorFiscalDocumentsEdoTasksIds(
				_unitOfWork,
				resendPeriodStart,
				cancellationToken);

			// Исключаем задачи, которые уже попали на переотправку в этом проходе:
			// в многочековом заказе у одной задачи может быть старый чек (< resendPeriodStart) и свежий (>= resendPeriodStart)
			var activeResendIdsSet = new HashSet<int>(activeResendTaskIds);
			var taskIdsToCancel = expiredTaskIds
				.Where(id => !activeResendIdsSet.Contains(id))
				.ToList();

			if(taskIdsToCancel.Count == 0)
			{
				return;
			}

			var cancelledTaskIds = new List<int>();

			foreach(var taskId in taskIdsToCancel)
			{
				try
				{
					using(var scope = _serviceScopeFactory.CreateScope())
					{
						var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
						var trueMarkCodeService = scope.ServiceProvider.GetRequiredService<ITrueMarkCodeHierarchyService>();

						var task = await uow.Session.GetAsync<ReceiptEdoTask>(taskId, cancellationToken);
						if(task == null
							|| _inactiveTaskStatuses.Contains(task.Status)
							|| task.ReceiptStatus != EdoReceiptStatus.Sending)
						{
							continue;
						}

						var hasSentOrCompletedDocuments = task.FiscalDocuments.Any(
							x => _sentOrCompletedFiscalDocumentStatuses.Contains(x.Status));

						if(hasSentOrCompletedDocuments)
						{
							_logger.LogWarning(
								"Отмена задачи №{ReceiptEdoTaskId} пропущена: присутствуют фискальные документы в активном или завершённом статусе",
								taskId);
							continue;
						}

						await trueMarkCodeService.RejectTaskProductCodesAsync(uow, task, cancellationToken);

						task.ProcessTaskCancellation(EdoTaskStatus.Cancelled, _expiredTaskCancellationReason);
						task.EndTime = DateTime.Now;
						await uow.SaveAsync(task, cancellationToken: cancellationToken);
						await uow.CommitAsync(cancellationToken);

						cancelledTaskIds.Add(taskId);
						_logger.LogInformation(
							"Задача №{ReceiptEdoTaskId} отменена из-за истечения срока повторной отправки фискального документа с ошибкой",
							taskId);
					}
				}
				catch(Exception ex)
				{
					_logger.LogError(
						ex,
						"Ошибка при отмене просроченной задачи №{ReceiptEdoTaskId} с ошибкой отправки фискального документа",
						taskId);
				}
			}

			_logger.LogInformation(
				"Отменено просроченных задач с ошибкой отправки фискального документа: {CancelledCount} (ID: {CancelledTaskIds})",
				cancelledTaskIds.Count,
				string.Join(", ", cancelledTaskIds));
		}

		private async Task TryResendFiscalDocuments(IEnumerable<int> receiptEdoTaskIds, CancellationToken cancellationToken)
		{
			var successCount = 0;

			foreach(var taskId in receiptEdoTaskIds)
			{
				var success = await TryResendFiscalDocument(taskId, cancellationToken);

				if(success)
				{
					successCount++;
				}
			}

			_logger.LogInformation("Повторная отправка фискальных документов завершена. " +
				"Всего задач для повторной отправки: {TotalCount}. " +
				"Успешно повторно отправлено: {SuccessCount}",
				receiptEdoTaskIds.Count(),
				successCount);
		}

		private async Task<bool> TryResendFiscalDocument(int receiptEdoTaskId, CancellationToken cancellationToken)
		{
			try
			{
				_logger.LogInformation(
					"Пытаемся повторно отправить фискальный документ с задачей {ReceiptEdoTaskId}",
					receiptEdoTaskId);

				await _publishEndpoint.Publish(
					new ReceiptReadyToSendEvent { ReceiptEdoTaskId = receiptEdoTaskId },
					cancellationToken);

				_logger.LogInformation(
					"Повторная отправка фискального документа с задачей {ReceiptEdoTaskId} успешно инициирована",
					receiptEdoTaskId);

				return true;

			}
			catch(Exception ex)
			{
				_logger.LogError(
					ex,
					"Ошибка при попытке повторной отправки фискального документа с задачей {ReceiptEdoTaskId}",
					receiptEdoTaskId);

				return false;
			}
		}
	}
}
