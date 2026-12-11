using Gamma.GtkWidgets;
using Gdk;
using Gtk;
using QS.Views.GtkUI;
using Vodovoz.Infrastructure;
using Vodovoz.ViewModels.TrueMark.CodesPool;
using static Vodovoz.ViewModels.TrueMark.CodesPool.CodesPoolViewModel;

namespace Vodovoz.Views.TrueMark
{
	public partial class CodesPoolView : TabViewBase<CodesPoolViewModel>
	{
		private const int _codesPoolPanelMinWidth = 1100;

		private readonly Color _isNotEnoughCodesColor = GdkColors.DangerBase;
		private readonly Color _baseColor = GdkColors.PrimaryBase;

		public CodesPoolView(CodesPoolViewModel viewModel) : base(viewModel)
		{
			Build();
			ConfigureDlg();
		}

		private void ConfigureDlg()
		{
			yvbox3.WidthRequest = _codesPoolPanelMinWidth;

			ytreeviewData.ColumnsConfig = ColumnsConfigFactory.Create<CodesPoolDataNode>()
				.AddColumn("GTIN").AddTextRenderer(node => node.Gtin)
				.AddColumn("Количество в пуле\nвсего").AddTextRenderer(node => node.CountInPool.ToString())
				.AddColumn("Количество в пуле\nдля чеков").AddTextRenderer(node => node.CountInPoolForReceipts.ToString())
				.AddColumn("Продано вчера\nвсего").AddTextRenderer(node => node.SoldYesterday.ToString())
				.AddColumn("Продано вчера\nпо чекам").AddTextRenderer(node => node.SoldYesterdayForReceipts.ToString())
				.AddColumn("Нехватка по заказам\nвсего").AddTextRenderer(node => node.MissingCodesInOrdersCount.ToString())
				.AddColumn("Нехватка по заказам\nпо чекам").AddTextRenderer(node => node.MissingCodesInOrdersCountForReceipts.ToString())
				.AddColumn("Номенклатуры").AddTextRenderer(node => node.Nomenclatures)
				.RowCells().AddSetter<CellRenderer>((cell, node) =>
				{
					cell.CellBackgroundGdk = node.IsNotEnoughCodes ? _isNotEnoughCodesColor : _baseColor;
				})
				.Finish();

			ytreeviewData.Binding
				.AddBinding(ViewModel, vm => vm.CodesPoolData, w => w.ItemsDataSource)
				.InitializeFromSource();

			ybuttonLoadCodesToPool.BindCommand(ViewModel.LoadCodesToPoolCommand);
			ybuttonRefresh.BindCommand(ViewModel.RefreshCommand);

			ConfigureEdoProblemsTable();
		}

		private void ConfigureEdoProblemsTable()
		{
			ytreeviewProblemsData.ColumnsConfig = ColumnsConfigFactory.Create<CodesPoolProblemDataNode>()
				.AddColumn("ЭДО задача").AddTextRenderer(node => node.EdoTaskId.ToString())
				.AddColumn("Заказ").AddTextRenderer(node => node.OrderId.ToString())
				.AddColumn("Дата задачи").AddTextRenderer(node => node.EdoTaskStartDate.ToString("dd.MM.yyyy"))
				.AddColumn("Ошибка").AddTextRenderer(node => node.ErrorName)
				.Finish();
			
			ytreeviewProblemsData.Binding
				.AddBinding(ViewModel, vm => vm.CodesPoolProblemData, w => w.ItemsDataSource)
				.AddBinding(ViewModel, vm => vm.SelectedCodesPoolProblemNode, w => w.SelectedRow)
				.InitializeFromSource();
			
			dateperiodProbles.Binding
				.AddBinding(ViewModel, vm => vm.EdoProblemStartDate, w => w.StartDate)
				.AddBinding(ViewModel, vm => vm.EdoProblemEndDate, w => w.EndDate)
				.InitializeFromSource();

			entryEdoTaskId.Binding
				.AddBinding(ViewModel, vm => vm.EdoTaskIdForSearch, w => w.Text)
				.InitializeFromSource();
			
			ybuttonRefreshProblemsTask.BindCommand(ViewModel.RefreshProblemsCommand);
			
			ybuttonResendTask.Binding
				.AddBinding(ViewModel, vm => vm.IsResendEnable, w => w.Sensitive)
				.InitializeFromSource();
			ybuttonResendTask.BindCommand(ViewModel.ResendEdoTaskCommand);
		}
	}
}
