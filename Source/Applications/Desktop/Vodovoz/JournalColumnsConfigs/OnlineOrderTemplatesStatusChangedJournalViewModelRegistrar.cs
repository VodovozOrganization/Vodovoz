using Gamma.ColumnConfig;
using Pango;
using Vodovoz.ViewModels.Journals.JournalNodes.Sales;
using Vodovoz.ViewModels.Journals.JournalViewModels.Sale;

namespace Vodovoz.JournalColumnsConfigs
{
	public class OnlineOrderTemplatesStatusChangedJournalViewModelRegistrar :
		ColumnsConfigRegistrarBase<OnlineOrderTemplatesStatusChangedJournalViewModel, OnlineOrderTemplatesStatusChangedJournalNode>
	{
		public override IColumnsConfig Configure(FluentColumnsConfig<OnlineOrderTemplatesStatusChangedJournalNode> config) =>
			config
				.AddColumn("Шаблон\nавтозаказа")
					.AddNumericRenderer(node => node.Id)
				.AddColumn("Инициатор")
					.AddTextRenderer(node => node.Initiator)
					.WrapMode(WrapMode.Word)
					.WrapWidth(350)
				.AddColumn("Дата и время")
					.AddTextRenderer(node => node.StatusChangedAtText)
				.AddColumn("Событие")
					.AddEnumRenderer(node => node.StatusChangedType)
				.AddColumn("Текущий статус")
					.AddEnumRenderer(node => node.TemplateStatus)
				.AddColumn("Причина архивации")
					.AddTextRenderer(node => string.IsNullOrWhiteSpace(node.ArchivingReason) ? "-" : node.ArchivingReason)
					.WrapMode(WrapMode.Word)
					.WrapWidth(350)
				.AddColumn("Исходный заказ")
					.AddNumericRenderer(node => node.SourceOnlineOrderId)
				.AddColumn("")
				.Finish();
	}
}
