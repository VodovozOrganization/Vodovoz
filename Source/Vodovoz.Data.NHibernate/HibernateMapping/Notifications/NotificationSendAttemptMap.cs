using FluentNHibernate.Mapping;
using Vodovoz.Domain.Notifications;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Notifications
{
	public class NotificationSendAttemptMap : ClassMap<NotificationSendAttempt>
	{
		public NotificationSendAttemptMap()
		{
			Table("notification_send_attempts");

			Id(x => x.Id).Column("id").GeneratedBy.Native();
			References(x => x.Notification).Column("sms_notification_id").Not.LazyLoad();
			Map(x => x.ChannelKind).Column("channel_kind");
			Map(x => x.Status).Column("status");
			Map(x => x.ProviderMessageId).Column("provider_message_id");
			Map(x => x.ErrorDescription).Column("error_description");
			Map(x => x.AttemptTime).Column("attempt_time");
			Map(x => x.DurationMilliseconds).Column("duration_ms");
		}
	}
}
