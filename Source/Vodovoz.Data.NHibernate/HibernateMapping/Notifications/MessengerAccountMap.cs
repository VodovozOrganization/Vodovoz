using FluentNHibernate.Mapping;
using Vodovoz.Domain.Notifications;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Notifications
{
	public class MessengerAccountMap : ClassMap<MessengerAccount>
	{
		public MessengerAccountMap()
		{
			Table("messenger_accounts");

			Id(x => x.Id).Column("id").GeneratedBy.Native();
			Map(x => x.ChannelKind).Column("channel_kind");
			Map(x => x.ExternalUserId).Column("external_user_id");
			Map(x => x.Phone).Column("phone");
			References(x => x.Counterparty).Column("counterparty_id");
			Map(x => x.IsActive).Column("is_active");
			Map(x => x.CreatedAt).Column("created_at");
			Map(x => x.ConsentGivenAt).Column("consent_given_at");
			Map(x => x.ConsentRevokedAt).Column("consent_revoked_at");
			Map(x => x.ConsentVersion).Column("consent_version");
		}
	}
}
