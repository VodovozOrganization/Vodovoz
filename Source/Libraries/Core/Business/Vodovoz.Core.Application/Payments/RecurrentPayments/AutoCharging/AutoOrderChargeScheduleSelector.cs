using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Vodovoz.Domain.Orders;
using Vodovoz.Settings.Sale;

namespace Vodovoz.Core.Application.Payments.RecurrentPayments.AutoCharging
{
	/// <inheritdoc cref="IAutoOrderChargeScheduleSelector"/>
	public class AutoOrderChargeScheduleSelector : IAutoOrderChargeScheduleSelector
	{
		private readonly ILogger<AutoOrderChargeScheduleSelector> _logger;
		private readonly IAutoOrderChargingSettings _settings;

		public AutoOrderChargeScheduleSelector(
			ILogger<AutoOrderChargeScheduleSelector> logger,
			IAutoOrderChargingSettings settings)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_settings = settings ?? throw new ArgumentNullException(nameof(settings));
		}

		/// <inheritdoc/>
		public int? GetDueAttemptNumber(
			OnlineOrder onlineOrder,
			IEnumerable<int> attemptedAttemptNumbers,
			DateTime now
			)
		{
			if(onlineOrder is null)
			{
				throw new ArgumentNullException(nameof(onlineOrder));
			}

			var deliveryDate = onlineOrder.DeliveryDate;

			if(deliveryDate == default)
			{
				// без даты доставки таймлайн не построить - списание по расписанию невозможно
				_logger.LogWarning(
					"У онлайн заказа {OnlineOrderId} не задана дата доставки, автосписание пропущено",
					onlineOrder.Id);

				return null;
			}

			IReadOnlyList<AutoOrderChargeAttemptTime> timeline;

			try
			{
				timeline = AutoOrderChargeAttemptTimeParser.Parse(_settings.AttemptsTimeline);
			}
			catch(FormatException ex)
			{
				_logger.LogError(
					ex,
					"Некорректный таймлайн попыток списания '{Timeline}', автосписание пропущено",
					_settings.AttemptsTimeline);

				return null;
			}

			var slots = AutoOrderChargeTimelineCalculator.BuildSlots(timeline, deliveryDate);

			return AutoOrderChargeTimelineCalculator.GetDueAttemptNumber(slots, attemptedAttemptNumbers, now);
		}

		/// <inheritdoc/>
		public int GetTimelineAttemptsCount()
		{
			try
			{
				return AutoOrderChargeAttemptTimeParser.Parse(_settings.AttemptsTimeline).Count;
			}
			catch(FormatException ex)
			{
				_logger.LogError(
					ex,
					"Некорректный таймлайн попыток списания '{Timeline}'",
					_settings.AttemptsTimeline);

				return 0;
			}
		}
	}
}
