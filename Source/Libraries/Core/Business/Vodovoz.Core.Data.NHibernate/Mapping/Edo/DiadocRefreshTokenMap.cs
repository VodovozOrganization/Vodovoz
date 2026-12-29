using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Edo
{
	public class DiadocRefreshTokenMap : ClassMap<DiadocRefreshToken>
	{
		public DiadocRefreshTokenMap()
		{
			Table("diadoc_refresh_tokens");
			DynamicUpdate();

			Id(x => x.Id).GeneratedBy.Native();
			Map(x => x.TokenKey).Column("token_key");
			Map(x => x.RefreshToken).Column("refresh_token");
			Map(x => x.UpdatedTime).Column("updated_time");
		}
	}
}
