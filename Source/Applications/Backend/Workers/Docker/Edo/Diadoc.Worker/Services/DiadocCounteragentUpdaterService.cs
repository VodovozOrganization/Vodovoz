using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Diadoc.Api;
using DiadocApi.Sdk.Auth;
using DiadocApi.Sdk.Configs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Documents;

namespace Edo.Diadoc.Worker.Services
{
	/// <summary>
	/// Опрашивает события по контрагентам в Диадоке и сохраняет статусы отношений
	/// </summary>
	public class DiadocCounteragentUpdaterService : BackgroundService
	{
		private const int EventsPerPage = 100;
		private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

		private readonly IServiceScopeFactory _scopeFactory;
		private readonly IDiadocApi _diadocApi;
		private readonly IDiadocBearerTokenProvider _tokenProvider;
		private readonly DiadocApiOptions _options;
		private readonly ILogger<DiadocCounteragentUpdaterService> _logger;

		public DiadocCounteragentUpdaterService(
			IServiceScopeFactory scopeFactory,
			IDiadocApi diadocApi,
			IDiadocBearerTokenProvider tokenProvider,
			DiadocApiOptions options,
			ILogger<DiadocCounteragentUpdaterService> logger)
		{
			_scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
			_diadocApi = diadocApi ?? throw new ArgumentNullException(nameof(diadocApi));
			_tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
			_options = options ?? throw new ArgumentNullException(nameof(options));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			while(!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await UpdateCounteragentsAsync(stoppingToken);
				}
				catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch(Exception exception)
				{
					_logger.LogError(exception, "Ошибка обновления отношений с контрагентами Диадока");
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

		private async Task UpdateCounteragentsAsync(CancellationToken cancellationToken)
		{
			if(string.IsNullOrWhiteSpace(_options.DefaultBoxId))
			{
				return;
			}

			using var scope = _scopeFactory.CreateScope();
			var uowFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();
			var counteragentRepository = scope.ServiceProvider.GetRequiredService<IDiadocCounteragentRepository>();
			var lastProcessTimeRepository = scope.ServiceProvider.GetRequiredService<IDiadocDocflowRepository>();

			using var uow = uowFactory.CreateWithoutRoot();
			var lastProcessTime = await lastProcessTimeRepository.GetLastProcessTimeAsync(
				uow,
				_options.DefaultBoxId,
				cancellationToken);

			if(lastProcessTime == null)
			{
				lastProcessTime = new DiadocEdoDocflowLastProcessTime
				{
					EdoAccountId = _options.DefaultBoxId
				};

				await uow.SaveAsync(lastProcessTime, cancellationToken: cancellationToken);
			}

			var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
			var response = await _diadocApi.GetCounteragentEventsAsync(
				token,
				_options.DefaultBoxId,
				lastProcessTime.LastProcessedCounteragentEventIndexKey,
				lastProcessTime.LastProcessedCounteragentEventTime.HasValue
					? lastProcessTime.LastProcessedCounteragentEventTime.Value.ToUniversalTime().Ticks
					: (long?)null,
				null,
				EventsPerPage);

			if(response.Events.Count == 0)
			{
				return;
			}

			foreach(var counteragentEvent in response.Events)
			{
				var counteragentBoxId = counteragentEvent.Counteragent?.CounteragentBoxId;

				if(string.IsNullOrWhiteSpace(counteragentBoxId))
				{
					continue;
				}

				var counteragent = await counteragentRepository.GetByBoxIdAsync(uow, counteragentBoxId, cancellationToken);

				if(counteragent == null)
				{
					counteragent = new DiadocCounteragent
					{
						CreationTime = DateTime.Now,
						CounteragentBoxId = counteragentBoxId
					};

					await uow.SaveAsync(counteragent, cancellationToken: cancellationToken);
				}

				counteragent.Status = counteragentEvent.Counteragent.Status.ToString();
				counteragent.LastEventId = counteragentEvent.EventId;
				counteragent.LastEventTime = new DateTime(counteragentEvent.Counteragent.EventTimestampTicks, DateTimeKind.Utc);
				counteragent.LastEventIndexKey = counteragentEvent.IndexKey;

				if(counteragentEvent.EventTypes.Any(
					eventType => eventType == global::Diadoc.Api.Proto.Events.CounteragentEventType.IInvitedCounteragent))
				{
					counteragent.InvitationSentTime ??= DateTime.Now;
				}

				await uow.SaveAsync(counteragent, cancellationToken: cancellationToken);
			}

			var lastEvent = response.Events.Last();
			lastProcessTime.LastProcessedCounteragentEventTime =
				new DateTime(lastEvent.Counteragent.EventTimestampTicks, DateTimeKind.Utc);
			lastProcessTime.LastProcessedCounteragentEventIndexKey = lastEvent.IndexKey;

			await uow.SaveAsync(lastProcessTime, cancellationToken: cancellationToken);
			await uow.CommitAsync(cancellationToken);
		}
	}
}
