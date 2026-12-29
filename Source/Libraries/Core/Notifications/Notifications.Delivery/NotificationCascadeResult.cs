using System;
using System.Collections.Generic;
using System.Linq;

namespace Notifications.Delivery
{
	/// <summary>
	/// Результат прохода по каскаду: чем закончилось и что происходило на каждом канале.
	/// </summary>
	public sealed class NotificationCascadeResult
	{
		private static readonly IReadOnlyList<NotificationDeliveryAttempt> _emptyAttempts =
			new List<NotificationDeliveryAttempt>();

		/// <summary>
		/// Создаёт результат
		/// </summary>
		public NotificationCascadeResult(
			NotificationCascadeOutcome outcome,
			IEnumerable<NotificationDeliveryAttempt> attempts = null,
			NotificationDeliveryStatus? status = null,
			NotificationChannelKind? channelKind = null,
			string providerMessageId = null,
			string errorDescription = null,
			DateTime? retryAfterUtc = null)
		{
			Outcome = outcome;
			Attempts = attempts?.ToList() ?? _emptyAttempts;
			Status = status;
			ChannelKind = channelKind;
			ProviderMessageId = providerMessageId;
			ErrorDescription = errorDescription;
			RetryAfterUtc = retryAfterUtc;
		}

		/// <summary>
		/// Чем закончился каскад
		/// </summary>
		public NotificationCascadeOutcome Outcome { get; }

		/// <summary>
		/// Канал, на котором каскад остановился
		/// </summary>
		public NotificationChannelKind? ChannelKind { get; }

		/// <summary>
		/// Статус, полученный от канала, на котором каскад остановился
		/// </summary>
		public NotificationDeliveryStatus? Status { get; }

		/// <summary>
		/// Идентификатор сообщения у провайдера, если канал его вернул
		/// </summary>
		public string ProviderMessageId { get; }

		/// <summary>
		/// Описание ошибки, если каскад не завершился доставкой
		/// </summary>
		public string ErrorDescription { get; }

		/// <summary>
		/// Когда можно повторить попытку, если каскад отложен
		/// </summary>
		public DateTime? RetryAfterUtc { get; }

		/// <summary>
		/// Все попытки в порядке выполнения
		/// </summary>
		public IReadOnlyList<NotificationDeliveryAttempt> Attempts { get; }

		/// <summary>
		/// Сообщение ушло в канал
		/// </summary>
		public bool IsDelivered => Outcome == NotificationCascadeOutcome.Delivered;

		/// <summary>
		/// Каскад нужно повторить позже тем же каналом
		/// </summary>
		public bool IsDeferred => Outcome == NotificationCascadeOutcome.Deferred;

		/// <inheritdoc/>
		public override string ToString()
		{
			var channel = ChannelKind.HasValue ? ChannelKind.Value.ToString() : "нет канала";

			return Outcome == NotificationCascadeOutcome.Delivered
				? $"{Outcome} через {channel}"
				: $"{Outcome} на канале {channel}: {ErrorDescription}";
		}
	}
}
