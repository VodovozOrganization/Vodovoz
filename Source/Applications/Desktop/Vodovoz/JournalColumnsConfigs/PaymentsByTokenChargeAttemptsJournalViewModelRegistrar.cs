using Gamma.ColumnConfig;
using Pango;
using Vodovoz.ViewModels.Journals.JournalNodes.Payments;
using Vodovoz.ViewModels.Journals.JournalViewModels.Payments;

namespace Vodovoz.JournalColumnsConfigs
{
	public class PaymentsByTokenChargeAttemptsJournalViewModelRegistrar
		: ColumnsConfigRegistrarBase<PaymentsByTokenChargeAttemptsJournalViewModel, PaymentsByTokenChargeAttemptsJournalNode>
	{
		public override IColumnsConfig Configure(FluentColumnsConfig<PaymentsByTokenChargeAttemptsJournalNode> config) =>
			config
				.AddColumn("Код")
					.AddNumericRenderer(node => node.Id)
				.AddColumn("Дата и время")
					.AddTextRenderer(node => node.CreatedAt.ToString())
				.AddColumn("Номер попытки")
					.AddNumericRenderer(node => node.Attempt)
				.AddColumn("Инициатор")
					.AddTextRenderer(node => node.InitiatorText)
				.AddColumn("Сумма")
					.AddNumericRenderer(node => node.Amount)
					.Digits(2)
				.AddColumn("Результат")
					.AddEnumRenderer(node => node.Result)
				.AddColumn("Время оплаты")
					.AddTextRenderer(node => node.PaidDate.ToString())
				.AddColumn("Информация по отказу")
					.AddTextRenderer(node => node.DeclineText)
					.WrapMode(WrapMode.Word)
					.WidthChars(350)
				.AddColumn("Транзакция")
					.AddTextRenderer(node => node.TransactionId)
				.AddColumn("")
				.Finish();
	}
}
