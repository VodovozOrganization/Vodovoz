using System;

namespace Notifications.Delivery
{
	/// <summary>
	/// Результат одной попытки отправки через канал.
	/// </summary>
	public sealed class NotificationDeliveryResult
	{
		private NotificationDeliveryResult(
			NotificationDeliveryStatus status,
			string providerMessageId,
			string errorDescription,
			DateTime? retryAfterUtc,
			bool isRecipientUnavailable = false)
		{
			Status = status;
			ProviderMessageId = providerMessageId;
			ErrorDescription = errorDescription;
			RetryAfterUtc = retryAfterUtc;
			IsRecipientUnavailable = isRecipientUnavailable;
		}

		/// <summary>
		/// Статус попытки
		/// </summary>
		public NotificationDeliveryStatus Status { get; }

		/// <summary>
		/// Идентификатор сообщения на стороне провайдера, если канал его вернул
		/// </summary>
		public string ProviderMessageId { get; }

		/// <summary>
		/// Описание ошибки или причины неприменимости канала
		/// </summary>
		public string ErrorDescription { get; }

		/// <summary>
		/// Время в UTC, раньше которого повторять попытку по этому каналу не имеет смысла
		/// </summary>
		public DateTime? RetryAfterUtc { get; }

		/// <summary>
		/// Канал сообщил, что получатель недоступен навсегда: бот заблокирован, пользователь
		/// запретил сообщения, диалог удалён. Привязку к такому каналу нужно снять
		/// </summary>
		public bool IsRecipientUnavailable { get; }

		/// <summary>
		/// Сообщение ушло в канал: либо доставлено, либо принято с отложенным статусом
		/// </summary>
		public bool IsDelivered =>
			Status == NotificationDeliveryStatus.Sent
			|| Status == NotificationDeliveryStatus.Accepted;

		/// <summary>
		/// Канал подтвердил отправку
		/// </summary>
		/// <param name="providerMessageId">Идентификатор сообщения у провайдера</param>
		public static NotificationDeliveryResult Sent(string providerMessageId = null) =>
			new NotificationDeliveryResult(NotificationDeliveryStatus.Sent, providerMessageId, null, null);

		/// <summary>
		/// Канал принял сообщение, финальный статус будет получен позже
		/// </summary>
		/// <param name="providerMessageId">Идентификатор сообщения у провайдера</param>
		public static NotificationDeliveryResult Accepted(string providerMessageId = null) =>
			new NotificationDeliveryResult(NotificationDeliveryStatus.Accepted, providerMessageId, null, null);

		/// <summary>
		/// Канал неприменим к получателю
		/// </summary>
		/// <param name="reason">Причина, по которой канал не используется</param>
		public static NotificationDeliveryResult NotApplicable(string reason) =>
			new NotificationDeliveryResult(
				NotificationDeliveryStatus.NotApplicable,
				null,
				RequireReason(reason),
				null);

		/// <summary>
		/// Временная ошибка: нужно повторить тот же канал, к следующему не переходим
		/// </summary>
		/// <param name="reason">Описание ошибки</param>
		/// <param name="retryAfterUtc">Время, раньше которого повторять не нужно</param>
		public static NotificationDeliveryResult RetryLater(string reason, DateTime? retryAfterUtc = null) =>
			new NotificationDeliveryResult(
				NotificationDeliveryStatus.RetryLater,
				null,
				RequireReason(reason),
				retryAfterUtc);

		/// <summary>
		/// Постоянная ошибка: каскад переходит к следующему каналу
		/// </summary>
		/// <param name="reason">Описание ошибки</param>
		/// <param name="recipientUnavailable">
		/// Получатель недоступен навсегда, привязку к каналу нужно снять
		/// </param>
		public static NotificationDeliveryResult Failed(string reason, bool recipientUnavailable = false) =>
			new NotificationDeliveryResult(
				NotificationDeliveryStatus.Failed,
				null,
				RequireReason(reason),
				null,
				recipientUnavailable);

		private static string RequireReason(string reason)
		{
			if(string.IsNullOrWhiteSpace(reason))
			{
				throw new ArgumentException("Причина должна быть заполнена", nameof(reason));
			}

			return reason;
		}
	}
}
