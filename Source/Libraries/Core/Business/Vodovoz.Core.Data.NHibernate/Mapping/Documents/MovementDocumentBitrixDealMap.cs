using FluentNHibernate.Mapping;
using Vodovoz.Core.Domain.Documents;

namespace Vodovoz.Core.Data.NHibernate.Mapping.Documents
{
	/// <summary>
	/// Маппинг записи на создание заявки в Битрикс24 по перемещению
	/// </summary>
	public class MovementDocumentBitrixDealMap : ClassMap<MovementDocumentBitrixDeal>
	{
		/// <summary>
		/// Настройка хранения записи на создание заявки
		/// </summary>
		public MovementDocumentBitrixDealMap()
		{
			Table("movement_document_bitrix_deals");

			HibernateMapping.DefaultAccess.CamelCaseField(Prefix.Underscore);

			Id(x => x.Id).Column("id").GeneratedBy.Native();

			Map(x => x.MovementDocumentId).Column("movement_document_id");
			Map(x => x.Status).Column("status");
			Map(x => x.CreationDate).Column("creation_date");
			Map(x => x.LastUpdateDate).Column("last_update_date");
			Map(x => x.BitrixItemId).Column("bitrix_item_id");
			Map(x => x.LastError).Column("last_error");
		}
	}
}
