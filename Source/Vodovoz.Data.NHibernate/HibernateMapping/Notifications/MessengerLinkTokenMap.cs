using FluentNHibernate.Mapping;
using Vodovoz.Domain.Notifications;

namespace Vodovoz.Data.NHibernate.HibernateMapping.Notifications
{
	public class MessengerLinkTokenMap : ClassMap<MessengerLinkToken>
	{
		public MessengerLinkTokenMap()
		{
			Table("messenger_link_tokens");

			Id(x => x.Id).Column("id").GeneratedBy.Native();
			Map(x => x.Token).Column("token");
			Map(x => x.Phone).Column("phone");
			References(x => x.Counterparty).Column("counterparty_id");
			Map(x => x.CreatedAt).Column("created_at");
			Map(x => x.ExpiresAt).Column("expires_at");
			Map(x => x.UsedAt).Column("used_at");
		}
	}
}
