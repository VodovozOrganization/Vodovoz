using System;
using System.Collections.Generic;
using System.Linq;
using Notifications.Delivery;
using QS.DomainModel.UoW;
using Vodovoz.Domain.Notifications;
using Vodovoz.Domain.Sms;
using Vodovoz.EntityRepositories.SmsNotifications;

namespace Vodovoz.Infrastructure.Persistance.SmsNotifications
{
	internal sealed class SmsNotificationRepository : ISmsNotificationRepository
	{
		/// <inheritdoc/>
		public IEnumerable<NewClientSmsNotification> GetNewClientSmsNotifications(IUnitOfWork uow, int counterpartyId)
		{
			return uow.Session.QueryOver<NewClientSmsNotification>()
				.Where(notification => notification.Counterparty.Id == counterpartyId)
				.List<NewClientSmsNotification>();
		}

		public IEnumerable<NewClientSmsNotification> GetUnsendedNewClientSmsNotifications(IUnitOfWork uow)
		{
			return uow.Session.QueryOver<NewClientSmsNotification>()
						.Where(x => x.Status == SmsNotificationStatus.New)
						.List();
		}

		public IEnumerable<UndeliveryNotApprovedSmsNotification> GetUnsendedUndeliveryNotApprovedSmsNotifications(IUnitOfWork uow)
		{
			return uow.Session.QueryOver<UndeliveryNotApprovedSmsNotification>()
				.Where(x => x.Status == SmsNotificationStatus.New)
				.List();
		}

		/// <inheritdoc/>
		public IEnumerable<CourierOnTheWaySmsNotification> GetUnsendedCourierOnTheWaySmsNotifications(IUnitOfWork uow)
		{
			return uow.Session.QueryOver<CourierOnTheWaySmsNotification>()
				.Where(x => x.Status == SmsNotificationStatus.New)
				.List();
		}

		/// <inheritdoc/>
		public bool HasCourierOnTheWaySmsNotification(IUnitOfWork uow, int orderId, int driverId)
		{
			return uow.Session.Query<CourierOnTheWaySmsNotification>()
				.Any(x => x.Order.Id == orderId && x.Driver.Id == driverId);
		}

		/// <inheritdoc/>
		public IEnumerable<SmsNotification> GetNotificationsForCascade(IUnitOfWork uow, DateTime now, int maxCount)
		{
			return uow.Session.QueryOver<SmsNotification>()
				.Where(notification => notification.Status == SmsNotificationStatus.New
					|| notification.Status == SmsNotificationStatus.Deferred)
				.And(notification => notification.NextAttemptTime == null || notification.NextAttemptTime <= now)
				.And(notification => notification.ExpiredTime == null || notification.ExpiredTime > now)
				.OrderBy(notification => notification.NotifyTime).Asc
				.Take(maxCount)
				.List();
		}

		/// <inheritdoc/>
		public int GetSendAttemptsCount(IUnitOfWork uow, int notificationId, NotificationChannelKind channelKind)
		{
			return uow.Session.Query<NotificationSendAttempt>()
				.Count(x => x.Notification.Id == notificationId && x.ChannelKind == channelKind);
		}
	}
}
