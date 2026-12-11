using Edo.Problems;
using Edo.Problems.Custom.Sources;
using Edo.Problems.Validation;
using Microsoft.Extensions.Logging;
using ModulKassa;
using ModulKassa.DTO;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Edo.Admin;
using Edo.Common;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Settings.Edo;

namespace Edo.Receipt.Sender
{
	public class ReceiptSender : IDisposable
	{
		private readonly ILogger<ReceiptSender> _logger;
		private readonly IUnitOfWork _uow;
		private readonly EdoProblemRegistrar _edoProblemRegistrar;
		private readonly CashboxClientProvider _cashboxClientProvider;
		private readonly FiscalDocumentFactory _fiscalDocumentFactory;
		private readonly EdoTaskValidator _edoTaskValidator;
		private readonly EdoCancellationService _edoCancellationService;
		private readonly IEdoReceiptSettings _edoReceiptSettings;
		private readonly ReceiptSendingFailedNotificationService _receiptSendingFailedNotificationService;
		private readonly IEdoOrderContactProvider _edoOrderContactProvider;
		private const int _maxProblemCustomMessageLength = 1000;

		public ReceiptSender(
			ILogger<ReceiptSender> logger,
			IUnitOfWork uow,
			EdoProblemRegistrar edoProblemRegistrar,
			CashboxClientProvider cashboxClientProvider,
			FiscalDocumentFactory fiscalDocumentFactory,
			EdoTaskValidator edoTaskValidator,
			EdoCancellationService edoCancellationService,
			IEdoReceiptSettings edoReceiptSettings,
			ReceiptSendingFailedNotificationService receiptSendingFailedNotificationService,
			IEdoOrderContactProvider edoOrderContactProvider
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_uow = uow ?? throw new ArgumentNullException(nameof(uow));
			_edoProblemRegistrar = edoProblemRegistrar ?? throw new ArgumentNullException(nameof(edoProblemRegistrar));
			_cashboxClientProvider = cashboxClientProvider ?? throw new ArgumentNullException(nameof(cashboxClientProvider));
			_fiscalDocumentFactory = fiscalDocumentFactory ?? throw new ArgumentNullException(nameof(fiscalDocumentFactory));
			_edoTaskValidator = edoTaskValidator ?? throw new ArgumentNullException(nameof(edoTaskValidator));
			_edoCancellationService = edoCancellationService ?? throw new ArgumentNullException(nameof(edoCancellationService));
			_edoReceiptSettings = edoReceiptSettings ?? throw new ArgumentNullException(nameof(edoReceiptSettings));
			_receiptSendingFailedNotificationService = receiptSendingFailedNotificationService
				?? throw new ArgumentNullException(nameof(receiptSendingFailedNotificationService));
			_edoOrderContactProvider = edoOrderContactProvider
				?? throw new ArgumentNullException(nameof(edoOrderContactProvider));
		}

		public async Task HandleReceiptSendEvent(int edoTaskId, CancellationToken cancellationToken)
		{
			var edoTask = _uow.GetById<ReceiptEdoTask>(edoTaskId);
			if(edoTask == null)
			{
				_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} не найдена.",
					edoTaskId);
				return;
			}

			if(edoTask.ReceiptStatus != EdoReceiptStatus.Sending)
			{
				_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} " +
					"находится в статусе {receiptTaskStatus} , " +
					"а должна быть в статусе {sendingStatus}.",
					edoTaskId, edoTask.ReceiptStatus, EdoReceiptStatus.Sending);
				return;
			}

			if(_edoCancellationService.IsEdoTaskMustBeCancelled(edoTask))
			{
				var reason = "Проблема с составом заказа. Сумма заказа или одна из позиций заказа меньше нуля";
				
				await _edoCancellationService.CancelTask(edoTaskId, reason, false, cancellationToken);
				return;
			}
			
			var isValid = await _edoTaskValidator.Validate(edoTask, cancellationToken);
			if(!isValid)
			{
				return;
			}

			switch(edoTask.Status)
			{
				case EdoTaskStatus.New:
					_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} " +
						"новая и не находится в работе.",
						edoTaskId);
					return;
				case EdoTaskStatus.Waiting:
					_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} " +
						"находится в ожидании решения внешних факторов и не находится в работе.",
						edoTaskId);
					return;
				case EdoTaskStatus.Problem:
					_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} " +
						"имеет не решенную проблему.",
						edoTaskId);
					return;
				case EdoTaskStatus.Completed:
					_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} " +
						"уже завершена.",
						edoTaskId);
					return;
				case EdoTaskStatus.Cancelled:
				case EdoTaskStatus.InCancellation:
					_logger.LogWarning("Невозможно отправить чек. Задача №{edoTaskId} " +
						"отменена или находится в процессе отмены ({Status}).",
						edoTaskId, edoTask.Status);
					return;
				case EdoTaskStatus.InProgress:
					// Корректный статус задачи, продолжаем выполнение
					break;
				default:
					throw new InvalidOperationException($"Неизвестный статус задачи ЭДО {edoTask.Status}");
			}

			if(edoTask.CashboxId == null)
			{
				throw new InvalidOperationException("Не указана касса для отправки чека. Должна проверяться валидацией задачи");
			}

			if(ReceiptSendPauseTimeHelper.IsNightPauseTime(
				DateTime.Now.TimeOfDay,
				_edoReceiptSettings.ReceiptSendPauseStartTime,
				_edoReceiptSettings.ReceiptSendPauseEndTime))
			{
				_logger.LogInformation(
					"Отправка чека по задаче №{edoTaskId} отложена до утра. Текущее время попадает в ночное окно {Start}-{End}.",
					edoTask.Id,
					_edoReceiptSettings.ReceiptSendPauseStartTime,
					_edoReceiptSettings.ReceiptSendPauseEndTime);

				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptSendPausedByNightTime>(
					edoTask,
					cancellationToken);

				return;
			}

			var actualContact = GetActualContact(edoTask);

			try
			{
				var cashboxClient = await _cashboxClientProvider.GetCashboxAsync(edoTask.CashboxId.Value, cancellationToken);
					
				// отправка чеков
				foreach(var edoFiscalDocument in edoTask.FiscalDocuments)
				{
					var result = await cashboxClient.CheckFiscalDocument(edoFiscalDocument.DocumentGuid.ToString(),cancellationToken);

					if(result.SendStatus == SendStatus.Error)
					{
						ActualizeContact(edoFiscalDocument, actualContact, edoTask.Id);
						var fiscalDocument = _fiscalDocumentFactory.CreateFiscalDocument(edoFiscalDocument);
						result = await cashboxClient.SendFiscalDocument(fiscalDocument, cancellationToken);
					}

					if(result.SendStatus == SendStatus.Error)
					{
						edoFiscalDocument.FailureMessage = result.ErrorMessage;
						edoFiscalDocument.Status = Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.SendError;
						continue;
					}

					_logger.LogInformation("Чек №{documentNumber} отправлен успешно.", edoFiscalDocument.DocumentNumber);

					edoFiscalDocument.Stage = FiscalDocumentStage.Sent;
					if(result.FiscalDocumentInfo != null)
					{
						edoFiscalDocument.Status = ReceiptConverters.ConvertFiscalDocumentStatus(result.FiscalDocumentInfo.Status);
						if(!string.IsNullOrEmpty(result.FiscalDocumentInfo.TimeStatusChangedString)
							&& DateTime.TryParse(result.FiscalDocumentInfo.TimeStatusChangedString, out var statusChangeTime))
						{
							edoFiscalDocument.StatusChangeTime = statusChangeTime;
						}
						else
						{
							edoFiscalDocument.StatusChangeTime = DateTime.Now;
						}

						if(result.FiscalDocumentInfo.Status == ModulKassa.DTO.FiscalDocumentStatus.Failed)
						{
							var failureInfo = result.FiscalDocumentInfo.FailureInfo;
							edoFiscalDocument.FailureMessage = !string.IsNullOrWhiteSpace(failureInfo?.Type) && !string.IsNullOrWhiteSpace(failureInfo?.Message)
								? $"{failureInfo.Type}: {failureInfo.Message}"
								: failureInfo?.Message ?? failureInfo?.Type ?? "Ошибка фискализации чека (статус Failed)";
						}

						if(result.FiscalDocumentInfo.FiscalInfo != null)
						{
							if(!string.IsNullOrEmpty(result.FiscalDocumentInfo.FiscalInfo.Date)
								&& DateTime.TryParse(result.FiscalDocumentInfo.FiscalInfo.Date, out var fiscalTime))
							{
								edoFiscalDocument.FiscalTime = fiscalTime;
							}
							edoFiscalDocument.FiscalNumber = result.FiscalDocumentInfo.FiscalInfo.FnDocNumber.ToString();
							edoFiscalDocument.FiscalMark = result.FiscalDocumentInfo.FiscalInfo.FnDocMark.ToString();
							edoFiscalDocument.FiscalKktNumber = result.FiscalDocumentInfo.FiscalInfo.KktNumber;
						}
					}
					else
					{
						edoFiscalDocument.Status = Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.Queued;
						edoFiscalDocument.StatusChangeTime = DateTime.Now;
					}
				}

				var hasFailure = edoTask.FiscalDocuments.Any(x => x.Status == Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.Failed);
				var hasSendErrors = edoTask.FiscalDocuments.Any(x => x.Status == Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.SendError);
				if(hasFailure || hasSendErrors)
				{
					var problemDocuments = edoTask.FiscalDocuments
						.Where(x => x.Status == Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.Failed
							|| x.Status == Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.SendError)
						.ToList();

					var problemSourceTypes = problemDocuments
						.Select(x => ReceiptSendFailureClassifier.Classify(x.FailureMessage))
						.Distinct()
						.ToList();

					var details = BuildReceiptSendingFailedDetails(problemDocuments);
					var orderId = edoTask.FormalEdoRequest?.Order?.Id;
					var cashboxId = edoTask.CashboxId;
					var problemSourceNames = problemSourceTypes
						.Select(ReceiptSendFailureClassifier.GetSourceName)
						.ToList();

					_logger.LogWarning(
						"Не удалось отправить некоторые чеки по задаче №{edoTaskId}. Источники: {ProblemSources}. {Details}",
						edoTask.Id,
						string.Join(", ", problemSourceNames),
						details);

					if(hasSendErrors)
					{
						await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
						await _uow.CommitAsync(cancellationToken);
					}

					await RegisterReceiptSendProblems(edoTask, problemSourceTypes, problemDocuments, cancellationToken);

					try
					{
						await _receiptSendingFailedNotificationService.NotifyAsync(
							edoTask.Id,
							orderId,
							cashboxId,
							problemSourceNames,
							details,
							cancellationToken);
					}
					catch(Exception notificationException)
					{
						_logger.LogError(
							notificationException,
							"Не удалось отправить уведомление об ошибке отправки чека по задаче №{edoTaskId}",
							edoTask.Id);
					}

					return;
				}

				SolveReceiptSendProblems(edoTask);

				edoTask.ReceiptStatus = EdoReceiptStatus.Sent;
			}
			catch(CashboxException ex)
			{
				_logger.LogWarning(ex, "Ошибка при отправке чека по задаче №{edoTaskId}", edoTask.Id);
				throw;
			}

			await _uow.SaveAsync(edoTask, cancellationToken: cancellationToken);
			await _uow.CommitAsync(cancellationToken);

			_logger.LogInformation("Все чеки по задаче №{edoTaskId} отправлены успешно.", edoTask.Id);
		}

		/// <summary>
		/// Актуальный контакт (email/телефон) из карточки клиента или точки доставки.
		/// </summary>
		/// <returns>Контакт или <see langword="null"/>, если заказа/контакта нет либо контакт невалиден.</returns>
		private string GetActualContact(ReceiptEdoTask edoTask)
		{
			var order = edoTask.FormalEdoRequest?.Order;

			if(order == null)
			{
				_logger.LogWarning(
					"Не удалось актуализировать контакт фискальных документов задачи №{edoTaskId}: в задаче отсутствует заказ.",
					edoTask.Id);
				return null;
			}

			EdoOrderAnyContact contact;

			try
			{
				contact = _edoOrderContactProvider.GetContact(order);
			}
			catch(OrderContactMissingException)
			{
				_logger.LogWarning(
					"Не удалось актуализировать контакт фискальных документов задачи №{edoTaskId}: в заказе №{orderId} нет подходящего контакта.",
					edoTask.Id,
					order.Id);

				return null;
			}

			if(!contact.IsValid)
			{
				_logger.LogWarning(
					"Не удалось актуализировать контакт фискальных документов задачи №{edoTaskId}: актуальный контакт заказа №{orderId} невалиден.",
					edoTask.Id,
					order.Id);

				return null;
			}

			return contact.StringValue;
		}

		/// <summary>
		/// Пишет актуальный контакт в документ, если он ещё не в кассе (None/SendError) и значение отличается.
		/// </summary>
		private void ActualizeContact(EdoFiscalDocument document, string actualContact, int edoTaskId)
		{
			if(actualContact == null
				|| (document.Status != Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.None
					&& document.Status != Vodovoz.Core.Domain.Edo.FiscalDocumentStatus.SendError)
				|| string.Equals(document.Contact, actualContact, StringComparison.Ordinal))
			{
				return;
			}

			_logger.LogInformation(
				"Контакт фискального документа №{documentNumber} (Id {documentId}) задачи №{edoTaskId} обновлён: {oldContact} -> {newContact}.",
				document.DocumentNumber,
				document.Id,
				edoTaskId,
				document.Contact,
				actualContact);

			document.Contact = actualContact;
		}

		private async Task RegisterReceiptSendProblems(
			ReceiptEdoTask edoTask,
			IReadOnlyCollection<Type> problemSourceTypes,
			IReadOnlyCollection<EdoFiscalDocument> problemDocuments,
			CancellationToken cancellationToken)
		{
			var sources = problemSourceTypes?.Count > 0
				? problemSourceTypes.ToList()
				: new List<Type> { typeof(ReceiptSendingFailed) };

			for(var i = 0; i < sources.Count; i++)
			{
				var disposeTaskUow = i == sources.Count - 1;
				var customMessage = BuildProblemCustomMessage(sources[i], problemDocuments);
				await RegisterReceiptSendProblem(edoTask, sources[i], customMessage, disposeTaskUow, cancellationToken);
			}
		}

		private async Task RegisterReceiptSendProblem(
			ReceiptEdoTask edoTask,
			Type problemSourceType,
			string customMessage,
			bool disposeTaskUow,
			CancellationToken cancellationToken)
		{
			if(problemSourceType == typeof(ReceiptSendHttpBadRequest))
			{
				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptSendHttpBadRequest>(
					edoTask, cancellationToken, customMessage, disposeTaskUow);
				return;
			}

			if(problemSourceType == typeof(ReceiptSendDocumentStatusNotFound))
			{
				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptSendDocumentStatusNotFound>(
					edoTask, cancellationToken, disposeTaskUow: disposeTaskUow);
				return;
			}

			if(problemSourceType == typeof(ReceiptSendSslError))
			{
				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptSendSslError>(
					edoTask, cancellationToken, disposeTaskUow: disposeTaskUow);
				return;
			}

			if(problemSourceType == typeof(ReceiptSendTransportError))
			{
				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptSendTransportError>(
					edoTask, cancellationToken, disposeTaskUow: disposeTaskUow);
				return;
			}

			if(problemSourceType == typeof(ReceiptFiscalizationFailed))
			{
				await _edoProblemRegistrar.RegisterCustomProblem<ReceiptFiscalizationFailed>(
					edoTask, cancellationToken, disposeTaskUow: disposeTaskUow);
				return;
			}

			await _edoProblemRegistrar.RegisterCustomProblem<ReceiptSendingFailed>(
				edoTask, cancellationToken, disposeTaskUow: disposeTaskUow);
		}

		private void SolveReceiptSendProblems(ReceiptEdoTask edoTask)
		{
			_edoProblemRegistrar.SolveCustomProblem<ReceiptSendHttpBadRequest>(edoTask);
			_edoProblemRegistrar.SolveCustomProblem<ReceiptSendDocumentStatusNotFound>(edoTask);
			_edoProblemRegistrar.SolveCustomProblem<ReceiptSendSslError>(edoTask);
			_edoProblemRegistrar.SolveCustomProblem<ReceiptSendTransportError>(edoTask);
			_edoProblemRegistrar.SolveCustomProblem<ReceiptFiscalizationFailed>(edoTask);
			_edoProblemRegistrar.SolveCustomProblem<ReceiptSendingFailed>(edoTask);
			// Историческое имя проблемы до переименования
			_edoProblemRegistrar.SolveCustomProblem(edoTask, "Custom.NotAllReceiptsWasSended");
		}

		/// <summary>
		/// Формирует подробности ответа МодульКассы для сохранения в описании проблемы.
		/// Текст ошибки документа для МодульКассы уже сформирован <c>CashboxHttpErrorFormatter</c> в <c>CashboxClient</c>
		/// и содержит код ответа и детали ответа кассы.
		/// </summary>
		/// <param name="problemSourceType">Тип источника проблемы.</param>
		/// <param name="problemDocuments">Документы задачи с ошибками отправки.</param>
		/// <returns>Подробности для сохранения в проблеме или <see langword="null"/>, если их нет.</returns>
		private static string BuildProblemCustomMessage(
			Type problemSourceType,
			IReadOnlyCollection<EdoFiscalDocument> problemDocuments)
		{
			if(problemSourceType != typeof(ReceiptSendHttpBadRequest)
				|| problemDocuments == null
				|| problemDocuments.Count == 0)
			{
				return null;
			}

			var messages = problemDocuments
				.Where(x => ReceiptSendFailureClassifier.Classify(x.FailureMessage) == problemSourceType)
				.Select(x => x.FailureMessage?.Trim())
				.Where(x => !string.IsNullOrWhiteSpace(x))
				.Distinct(StringComparer.Ordinal)
				.ToList();

			if(messages.Count == 0)
			{
				return null;
			}

			var customMessage = string.Join("; ", messages);

			return customMessage.Length > _maxProblemCustomMessageLength
				? customMessage.Substring(0, _maxProblemCustomMessageLength - 3) + "..."
				: customMessage;
		}

		private static string BuildReceiptSendingFailedDetails(
			IReadOnlyCollection<EdoFiscalDocument> problemDocuments)
		{
			if(problemDocuments == null || problemDocuments.Count == 0)
			{
				return "Детали ошибки отправки недоступны";
			}

			var parts = new List<string>();
			foreach(var document in problemDocuments)
			{
				var failureMessage = string.IsNullOrWhiteSpace(document.FailureMessage)
					? "описание ошибки отсутствует"
					: document.FailureMessage;

				parts.Add($"Чек {document.DocumentNumber}: {failureMessage}");
			}

			return string.Join("; ", parts);
		}

		public void Dispose()
		{
			_uow.Dispose();
		}
	}
}
