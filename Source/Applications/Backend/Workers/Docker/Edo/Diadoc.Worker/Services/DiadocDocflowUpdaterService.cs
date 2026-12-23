using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using Diadoc.Api.Proto;
using Diadoc.Api.Proto.Docflow;
using Diadoc.Api.Proto.Documents;
using Diadoc.Api.Proto.OuterDocflows;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Edo.Contracts.Messages.Events;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;
using Vodovoz.Core.Domain.Edo;

namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Опрашивает API Диадока на изменения документооборотов и сохраняет состояние
	/// </summary>
	public class DiadocDocflowUpdaterService : BackgroundService
	{
		private const int EventsPerPage = 100;
		private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

		private readonly IServiceScopeFactory _scopeFactory;
		private readonly IDiadocApi _diadocApi;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly ILogger<DiadocDocflowUpdaterService> _logger;
		private readonly IPublishEndpoint _publishEndpoint;

		public DiadocDocflowUpdaterService(
			IServiceScopeFactory scopeFactory,
			IDiadocApi diadocApi,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			IPublishEndpoint publishEndpoint,
			ILogger<DiadocDocflowUpdaterService> logger)
		{
			_scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while(!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await UpdateDocflowsAsync(stoppingToken);
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Ошибка обновления документооборотов Диадока");
				}

				try
				{
					await Task.Delay(PollInterval, stoppingToken);
				}
				catch(OperationCanceledException)
				{
					break;
				}
			}
		}

		private async Task UpdateDocflowsAsync(CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				_logger.LogWarning("Не задан ЭДО-аккаунт (DiadocApiOptions:DefaultBoxId), опрос пропущен");
				return;
			}

			using var scope = _scopeFactory.CreateScope();
			var uowFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();
			var repository = scope.ServiceProvider.GetRequiredService<IDiadocDocflowRepository>();
			var containerRepository = scope.ServiceProvider.GetRequiredService<IDiadocOutgoingContainerRepository>();

			using var uow = uowFactory.CreateWithoutRoot();
			var lastProcessTime = await repository.GetLastProcessTimeAsync(uow, _options.DefaultBoxId, cancellationToken);

			if(lastProcessTime == null)
			{
				lastProcessTime = new DiadocEdoDocflowLastProcessTime
				{
					EdoAccountId = _options.DefaultBoxId
				};

				await uow.SaveAsync(lastProcessTime, cancellationToken: cancellationToken);
			}

			var request = new GetDocflowEventsRequest
			{
				Filter = new TimeBasedFilter
				{
					SortDirection = SortDirection.Ascending
				},
				PopulateDocuments = true,
				Limit = EventsPerPage
			};

			if(lastProcessTime.LastProcessedEventTime.HasValue)
			{
				request.Filter.FromTimestamp = new Timestamp
				{
					Ticks = lastProcessTime.LastProcessedEventTime.Value.ToUniversalTime().Ticks
				};
			}

			if(!string.IsNullOrWhiteSpace(lastProcessTime.LastProcessedEventIndexKey))
			{
				request.AfterIndexKey = Convert.FromBase64String(lastProcessTime.LastProcessedEventIndexKey);
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var response = await _diadocApi.Docflow.GetDocflowEventsV5Async(token, _options.DefaultBoxId, request);

			if(response.Events.Count == 0)
			{
				return;
			}

			foreach(var docflowEvent in response.Events)
			{
				await UpdateDocflowAsync(uow, repository, containerRepository, docflowEvent, cancellationToken);
			}

			var lastEvent = response.Events.Last();
			lastProcessTime.LastProcessedEventTime = new DateTime(lastEvent.Timestamp.Ticks, DateTimeKind.Utc);
			lastProcessTime.LastProcessedEventIndexKey = Convert.ToBase64String(lastEvent.IndexKey);

			await uow.SaveAsync(lastProcessTime, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}

		private async Task UpdateDocflowAsync(
			IUnitOfWork uow,
			IDiadocDocflowRepository repository,
			IDiadocOutgoingContainerRepository containerRepository,
			DocflowEventV5 docflowEvent,
			CancellationToken cancellationToken)
		{
			var documentId = docflowEvent.DocumentId;
			var docflow = await repository.GetByDocumentIdAsync(
				uow,
				documentId.MessageId,
				documentId.EntityId,
				cancellationToken);

			if(docflow == null)
			{
				docflow = new DiadocDocflow
				{
					CreationTime = DateTime.Now,
					MessageId = documentId.MessageId,
					EntityId = documentId.EntityId,
					DocFlowState = EdoDocFlowStatus.NotStarted,
					StateChangeTime = DateTime.Now
				};

				await uow.SaveAsync(docflow, cancellationToken: cancellationToken);
			}

			var document = docflowEvent.Document;
			var info = document?.DocumentInfo;
			var fullVersion = info?.FullVersion;

			if(fullVersion != null)
			{
				docflow.TypeNamedId = fullVersion.TypeNamedId;
				docflow.Function = fullVersion.Function;
				docflow.Version = fullVersion.Version;
			}

			if(info != null)
			{
				docflow.WorkflowId = info.WorkflowId;
				docflow.DocumentDirection = info.DocumentDirection.ToString();
				if(info.DocumentDirection == DocumentDirection.Inbound)
				{
					docflow.IsReceived = true;
				}

				if(int.TryParse(info.CustomDocumentId, out var outgoingDocumentId))
				{
					docflow.EdoDocumentId = outgoingDocumentId;
				}
			}

			docflow.LastEventId = docflowEvent.EventId;
			docflow.LastEventTime = new DateTime(docflowEvent.Timestamp.Ticks, DateTimeKind.Utc);
			docflow.LastEventIndexKey = Convert.ToBase64String(docflowEvent.IndexKey);

			var status = document?.Docflow?.DocflowStatus?.PrimaryStatus;

			var newState = docflow.DocFlowState;

			if(document?.Docflow != null || status != null)
			{
				if(status != null)
				{
					docflow.StatusText = status.StatusText;
				}

				newState = DiadocDocflowStatusResolver.Resolve(document?.Docflow, status?.Severity);
			}

			if(docflow.DocFlowState != newState)
			{
				docflow.DocFlowState = newState;
				docflow.StateChangeTime = DateTime.Now;
			}

			if(newState == EdoDocFlowStatus.Error && status != null)
			{
				docflow.ErrorMessage = status.StatusText;
			}

			var hasFinishedReceipt = HasFinishedReceipt(document);

			if(hasFinishedReceipt && !docflow.IsReceived)
			{
				docflow.IsReceived = true;
			}

			var trueMarkStatus = DiadocDocflowStatusMapper.MapTrueMarkStatus(
				GetLatestTtGisStatus(document?.Docflow?.OuterDocflows)?.NamedId
				?? GetLatestTtGisStatus(document?.Docflow?.Revocation?.OuterDocflows)?.NamedId);

			if(trueMarkStatus.HasValue)
			{
				docflow.TrueMarkTraceabilityStatus = trueMarkStatus;
			}

			await uow.SaveAsync(docflow, cancellationToken: cancellationToken);
			await UpdateOutgoingDocumentAsync(
				uow,
				docflow,
				document?.Docflow?.Revocation?.RevocationStatus,
				cancellationToken);
			var container = await UpdateOutgoingContainerAsync(uow, containerRepository, docflow, cancellationToken);
			await _publishEndpoint.Publish(new DiadocDocflowUpdatedEvent
			{
				EdoOutgoingDocumentId = docflow.EdoDocumentId,
				EdoTaskId = container?.EdoTaskId ?? 0,
				DocFlowState = docflow.DocFlowState.ToString(),
				StatusText = docflow.StatusText,
				ErrorMessage = docflow.ErrorMessage,
				StatusChangeTime = docflow.StateChangeTime,
				IsReceived = docflow.IsReceived,
				IsReceipt = hasFinishedReceipt,
				RevocationStatus = document?.Docflow?.Revocation?.RevocationStatus.ToString(),
				TrueMarkTraceabilityStatus = docflow.TrueMarkTraceabilityStatus?.ToString()
			}, cancellationToken);
		}

		private static bool HasFinishedReceipt(DocumentWithDocflowV5 document)
		{
			var titles = document?.Docflow?.Titles;

			if(titles == null)
			{
				return false;
			}

			return titles
				.Where(x => x?.ParticipantDocflows != null)
				.SelectMany(x => x.ParticipantDocflows)
				.Any(x => x?.Receipt != null
					&& (x.Receipt.IsFinished
						|| x.Receipt.Status == GeneralReceiptStatus.Finished
						|| x.Receipt.Confirmation?.IsFinished == true));
		}

		private static Status GetLatestTtGisStatus(
			IEnumerable<OuterDocflowV5> outerDocflows)
		{
			var ttGis = outerDocflows?
				.FirstOrDefault(x => string.Equals(x.DocflowNamedId, "TtGis", StringComparison.OrdinalIgnoreCase));

			var latestStatus = ttGis?.StatusEntities?
				.FirstOrDefault(x => x.Status != null
					&& string.Equals(x.Status.EntityId, ttGis.LatestStatusEntityId, StringComparison.OrdinalIgnoreCase))
				?.Status;

			return latestStatus ?? ttGis?.StatusEntities?.LastOrDefault(x => x.Status != null)?.Status;
		}

		private static async Task<DiadocOutgoingContainer> UpdateOutgoingContainerAsync(
			IUnitOfWork uow,
			IDiadocOutgoingContainerRepository repository,
			DiadocDocflow docflow,
			CancellationToken cancellationToken)
		{
			if(docflow.EdoDocumentId <= 0)
			{
				return null;
			}

			var container = await repository.GetByEdoDocumentIdAsync(uow, docflow.EdoDocumentId, cancellationToken);

			if(container == null)
			{
				return container;
			}

			switch(docflow.DocFlowState)
			{
				case EdoDocFlowStatus.Sent:
					container.Status = DiadocOutgoingContainerStatus.Sent;
					container.ErrorMessage = null;
					break;
				case EdoDocFlowStatus.Succeed:
					container.Status = DiadocOutgoingContainerStatus.Succeeded;
					container.ErrorMessage = null;
					break;
				case EdoDocFlowStatus.Warning:
					container.Status = DiadocOutgoingContainerStatus.Warning;
					container.ErrorMessage = docflow.StatusText;
					break;
				case EdoDocFlowStatus.Error:
					container.Status = DiadocOutgoingContainerStatus.Error;
					container.ErrorMessage = docflow.ErrorMessage ?? docflow.StatusText;
					break;
				case EdoDocFlowStatus.Cancelled:
					container.Status = DiadocOutgoingContainerStatus.Cancelled;
					break;
				case EdoDocFlowStatus.WaitingForCancellation:
					container.Status = DiadocOutgoingContainerStatus.WaitingForCancellation;
					container.ErrorMessage = null;
					break;
				case EdoDocFlowStatus.NotAccepted:
					container.Status = DiadocOutgoingContainerStatus.NotAccepted;
					break;
			}

			await uow.SaveAsync(container, cancellationToken: cancellationToken);
			return container;
		}

		private static async Task UpdateOutgoingDocumentAsync(
			IUnitOfWork uow,
			DiadocDocflow docflow,
			RevocationStatus? revocationStatus,
			CancellationToken cancellationToken)
		{
			if(docflow.EdoDocumentId <= 0)
			{
				return;
			}

			var outgoingDocument = await uow.Session.GetAsync<OutgoingEdoDocument>(
				docflow.EdoDocumentId,
				cancellationToken);

			if(outgoingDocument == null)
			{
				return;
			}

			var status = DiadocDocflowStatusMapper.MapEdoDocumentStatus(docflow.DocFlowState);

			if(outgoingDocument.Status != status)
			{
				outgoingDocument.Status = status;
			}

			if(!outgoingDocument.SendTime.HasValue)
			{
				outgoingDocument.SendTime = DateTime.Now;
			}

			if(status == EdoDocumentStatus.Succeed && !outgoingDocument.AcceptTime.HasValue)
			{
				outgoingDocument.AcceptTime = DateTime.Now;
			}

			if(revocationStatus == RevocationStatus.RevocationIsRequestedByMe)
			{
				outgoingDocument.CancellationRequestTime ??= DateTime.Now;
			}
			else if(revocationStatus == RevocationStatus.RevocationRejected
				|| revocationStatus == RevocationStatus.RevocationStatusNone)
			{
				outgoingDocument.CancellationRequestTime = null;
			}

			await uow.SaveAsync(outgoingDocument, cancellationToken: cancellationToken);
		}


		private static EdoDocFlowStatus MapStatus(string severity)
		{
			switch(severity)
			{
				case "Success":
					return EdoDocFlowStatus.Succeed;
				case "Warning":
					return EdoDocFlowStatus.Warning;
				case "Error":
					return EdoDocFlowStatus.Error;
				default:
					return EdoDocFlowStatus.InProgress;
			}
		}
	}
}
