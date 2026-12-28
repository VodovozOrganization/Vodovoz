using MassTransit;
using Microsoft.Extensions.Logging;
using Mindbox.Library.Contracts;
using NHibernate;
using NHibernate.Criterion;
using QS.DomainModel.UoW;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TransactionalOutbox.MassTransit;
using Vodovoz.Core.Domain.Clients.Mindbox;
using Vodovoz.Domain.Client;
using Vodovoz.Settings.Database.Mindbox;

namespace Mindbox.Library.Services
{
	/// <inheritdoc />
	public sealed class MindboxCounterpartyEnqueuer : IMindboxCounterpartyEnqueuer
	{
		private readonly IUnitOfWorkFactory _unitOfWorkFactory;
		private readonly IUnitOfWorkOutbox<IBus> _outbox;
		private readonly IMindboxSettings _settings;
		private readonly ILogger<MindboxCounterpartyEnqueuer> _logger;

		public MindboxCounterpartyEnqueuer(
			IUnitOfWorkFactory unitOfWorkFactory,
			IUnitOfWorkOutbox<IBus> outbox,
			IMindboxSettings settings,
			ILogger<MindboxCounterpartyEnqueuer> logger)
		{
			_unitOfWorkFactory = unitOfWorkFactory ?? throw new ArgumentNullException(nameof(unitOfWorkFactory));
			_outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		/// <inheritdoc />
		public async Task<int> EnqueueNewCounterpartiesAsync(CancellationToken cancellationToken)
		{
			if(!_settings.IsEnabled)
			{
				return 0;
			}

			if(cancellationToken.IsCancellationRequested)
			{
				return 0;
			}

			var batchSize = Math.Max(1, _settings.EnqueueBatchSize);

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot("Постановка контрагентов в очередь Mindbox"))
			{
				var fromId = _settings.LastEnqueuedCounterpartyId > 0
					? _settings.LastEnqueuedCounterpartyId
					: 0;

				// Новые и Unknown-контрагенты выбираются отдельными страницами.
				// Иначе большое количество старых Unknown может вытеснить новые записи из батча.
				var newCounterparties = GetNewCounterparties(unitOfWork, batchSize, fromId);
				var unknownCounterparties = GetUnknownCounterparties(unitOfWork, batchSize);
				var counterparties = newCounterparties
					.Concat(unknownCounterparties)
					.OrderBy(counterparty => counterparty.Id)
					.ToList();

				if(counterparties.Count == 0)
				{
					return 0;
				}

				var now = DateTime.UtcNow;
				var states = GetStates(unitOfWork, counterparties);
				var publishEndpoint = _outbox.GetPublishEndpoint(unitOfWork);
				var maxNewCounterpartyId = newCounterparties.Count > 0
					? newCounterparties.Max(counterparty => counterparty.Id)
					: (int?)null;

				foreach(var counterparty in counterparties)
				{
					var isNewState = !states.TryGetValue(counterparty.Id, out var state);

					if(isNewState)
					{
						state = new MindboxCounterpartyState
						{
							CounterpartyId = counterparty.Id,
							CreatedAt = now
						};

						states[counterparty.Id] = state;
					}

					if(!state.TransactionId.HasValue || state.TransactionId.Value == Guid.Empty)
					{
						state.TransactionId = Guid.NewGuid();
					}

					state.Status = MindboxCounterpartyOutboxStatus.Queued;
					state.UpdatedAt = now;

					if(isNewState)
					{
						// Id задаётся вручную (counterparty_id), поэтому нужен явный Insert.
						unitOfWork.Session.Save(state);
					}
					else
					{
						unitOfWork.Save(state);
					}

					await publishEndpoint.Publish(
						new MindboxCounterpartySendMessage
						{
							CounterpartyId = counterparty.Id,
							TransactionId = state.TransactionId.Value
						},
						cancellationToken)
						.ConfigureAwait(false);
				}

				await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

				if(maxNewCounterpartyId.HasValue)
				{
					// Курсор двигаем только по новым контрагентам и только монотонно.
					// Старые Unknown из отдельной выборки не должны откатывать его назад.
					_settings.SetLastEnqueuedCounterpartyId(Math.Max(fromId, maxNewCounterpartyId.Value));
				}

				_logger.LogInformation(
					"Опубликовано в outbox Mindbox контрагентов: {Count}, новых: {NewCount}, Unknown: {UnknownCount}",
					counterparties.Count,
					newCounterparties.Count,
					unknownCounterparties.Count);

				return counterparties.Count;
			}
		}

		/// <inheritdoc />
		public async Task EnqueueCounterpartyAsync(int counterpartyId, CancellationToken cancellationToken)
		{
			if(!_settings.IsEnabled)
			{
				return;
			}

			if(cancellationToken.IsCancellationRequested)
			{
				return;
			}

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot("Постановка контрагента в очередь Mindbox"))
			{
				var counterparty = unitOfWork.GetById<Counterparty>(counterpartyId);

				if(counterparty is null)
				{
					_logger.LogWarning(
						"Контрагент {CounterpartyId} не найден, постановка в очередь Mindbox пропущена",
						counterpartyId);

					return;
				}

				var state = unitOfWork.Session.Get<MindboxCounterpartyState>(counterpartyId);

				if(state?.Status == MindboxCounterpartyOutboxStatus.Sent)
				{
					return;
				}

				var now = DateTime.UtcNow;
				var isNewState = state is null;

				if(isNewState)
				{
					state = new MindboxCounterpartyState
					{
						CounterpartyId = counterpartyId,
						CreatedAt = now
					};
				}

				if(!state.TransactionId.HasValue || state.TransactionId.Value == Guid.Empty)
				{
					state.TransactionId = Guid.NewGuid();
				}

				state.Status = MindboxCounterpartyOutboxStatus.Queued;
				state.UpdatedAt = now;

				if(isNewState)
				{
					// Id задаётся вручную (counterparty_id), поэтому нужен явный Insert.
					unitOfWork.Session.Save(state);
				}
				else
				{
					unitOfWork.Save(state);
				}

				await _outbox.GetPublishEndpoint(unitOfWork)
					.Publish(
						new MindboxCounterpartySendMessage
						{
							CounterpartyId = counterpartyId,
							TransactionId = state.TransactionId.Value
						},
						cancellationToken)
					.ConfigureAwait(false);

				await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

				_logger.LogInformation(
					"Контрагент {CounterpartyId} поставлен в очередь Mindbox",
					counterpartyId);
			}
		}

		/// <inheritdoc />
		public async Task MarkForRetryAsync(int counterpartyId, CancellationToken cancellationToken)
		{
			if(cancellationToken.IsCancellationRequested)
			{
				return;
			}

			using(var unitOfWork = _unitOfWorkFactory.CreateWithoutRoot("Возврат контрагента в очередь Mindbox"))
			{
				var state = unitOfWork.Session.Get<MindboxCounterpartyState>(counterpartyId);

				if(state is null
					|| state.Status == MindboxCounterpartyOutboxStatus.Sent
					|| state.Status == MindboxCounterpartyOutboxStatus.DataError
					|| state.Status == MindboxCounterpartyOutboxStatus.Error)
				{
					return;
				}

				if(state.Status == MindboxCounterpartyOutboxStatus.Unknown)
				{
					return;
				}

				state.Status = MindboxCounterpartyOutboxStatus.Unknown;
				state.UpdatedAt = DateTime.UtcNow;
				unitOfWork.Save(state);

				await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

				_logger.LogInformation(
					"Контрагент {CounterpartyId} переведен в ожидание повторной отправки в Mindbox",
					counterpartyId);
			}
		}

		private static IList<Counterparty> GetNewCounterparties(
			IUnitOfWork unitOfWork,
			int batchSize,
			int fromId)
		{
			Counterparty counterpartyAlias = null;
			MindboxCounterpartyState stateAlias = null;

			var stateForCounterparty = QueryOver.Of<MindboxCounterpartyState>(() => stateAlias)
				.Where(state => state.CounterpartyId == counterpartyAlias.Id)
				.Select(state => state.CounterpartyId);

			return unitOfWork.Session
				.QueryOver<Counterparty>(() => counterpartyAlias)
				.WithSubquery.WhereNotExists(stateForCounterparty)
				.Where(counterparty => counterparty.Id > fromId)
				.OrderBy(counterparty => counterparty.Id).Asc
				.Take(batchSize)
				.List();
		}

		private static IList<Counterparty> GetUnknownCounterparties(
			IUnitOfWork unitOfWork,
			int batchSize)
		{
			Counterparty counterpartyWithUnknownStateAlias = null;
			MindboxCounterpartyState unknownStateAlias = null;

			var unknownStateForCounterparty = QueryOver.Of<MindboxCounterpartyState>(() => unknownStateAlias)
				.Where(state => state.CounterpartyId == counterpartyWithUnknownStateAlias.Id)
				.And(state => state.Status == MindboxCounterpartyOutboxStatus.Unknown)
				.Select(state => state.CounterpartyId);

			return unitOfWork.Session
				.QueryOver<Counterparty>(() => counterpartyWithUnknownStateAlias)
				.WithSubquery.WhereExists(unknownStateForCounterparty)
				.OrderBy(counterparty => counterparty.Id).Asc
				.Take(batchSize)
				.List();
		}

		private static IDictionary<int, MindboxCounterpartyState> GetStates(
			IUnitOfWork unitOfWork,
			IList<Counterparty> counterparties)
		{
			var counterpartyIds = counterparties
				.Select(counterparty => counterparty.Id)
				.Cast<object>()
				.ToArray();

			return unitOfWork.Session
				.QueryOver<MindboxCounterpartyState>()
				.WhereRestrictionOn(state => state.CounterpartyId)
				.IsIn(counterpartyIds)
				.List()
				.ToDictionary(state => state.CounterpartyId);
		}
	}
}
