using Gamma.ColumnConfig;
using Pango;
using Vodovoz.ViewModels.Journals.JournalNodes.Sales;
using Vodovoz.ViewModels.Journals.JournalViewModels.Sale;

namespace Vodovoz.JournalColumnsConfigs
{
	public class OnlineOrderTemplatesJournalRegistrar :
		ColumnsConfigRegistrarBase<OnlineOrderTemplatesJournalViewModel, OnlineOrderTemplatesJournalNode>
	{
		public override IColumnsConfig Configure(FluentColumnsConfig<OnlineOrderTemplatesJournalNode> config) =>
			config
				.AddColumn("Номер")
					.AddNumericRenderer(node => node.Id)
				.AddColumn("Клиент")
					.AddTextRenderer(node => node.CounterpartyName)
					.WrapMode(WrapMode.Word)
					.WrapWidth(350)
				.AddColumn("Телефон")
					.AddTextRenderer(node => node.ContactPhone)
				.AddColumn("Адрес")
					.AddTextRenderer(node => node.CompiledAddress)
					.WrapMode(WrapMode.Word)
					.WrapWidth(500)
				.AddColumn("Статус")
					.AddEnumRenderer(node => node.Status)
				.AddColumn("Оплата")
					.AddEnumRenderer(node => node.PaymentType)
				.AddColumn("Периодичность")
					.AddTextRenderer(node => node.Frequency)
				.AddColumn("Время доставки")
					.AddTextRenderer(node => node.IsSelfDelivery ? "-" : node.DeliveryTime)
				.AddColumn("День/Число")
					.AddTextRenderer(node => node.DeliveryDayOrDayOfMonth)
				.AddColumn("Ближайшая\nдоставка")
					.AddTextRenderer(node => node.NearestDeliveryDate)
				.AddColumn("Последний заказ")
					.AddTextRenderer(node => node.LastOnlineOrderIdFromTemplate.HasValue
						? node.LastOnlineOrderIdFromTemplate.ToString()
						: string.Empty)
				.AddColumn("Автор")
					.AddTextRenderer(node => node.Author)
				.AddColumn("Дата изменения")
					.AddTextRenderer(node => node.LastChangesDate.ToShortDateString())
				.AddColumn("")
				.Finish();
	}
}
