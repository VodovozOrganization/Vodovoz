using DateTimeHelpers;
using QS.Commands;
using QS.Dialog;
using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Services.FileDialog;
using QS.Services;
using QS.ViewModels;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using Vodovoz.EntityRepositories.Cash;
using Vodovoz.Models.Cash;
using Vodovoz.ViewModels.Factories;

namespace Vodovoz.ViewModels.Cash.Reports
{
	public partial class CashFlowAnalysisViewModel : DialogTabViewModelBase
	{
		private readonly Color _accentColor = Color.FromArgb(249, 191, 143);

		private readonly IFileDialogService _fileDialogService;
		private readonly ICommonServices _commonServices;
		private readonly CashFlowDdsReportRenderer _cashFlowDdsReportRenderer;
		private readonly ICashRepository _cashRepository;
		private bool _canGenerateDdsReport = true;

		private DateTime _startDate;
		private DateTime _endDate;
		private CashFlowDdsReport _report;
		private bool _hideCategoriesWithoutDocuments;
		private CashFlowDdsReport.ReportMode _reportMode;

		/// <summary>
		/// Создаёт модель вкладки анализа движения денежных средств
		/// </summary>
		/// <param name="unitOfWorkFactory">Фабрика UnitOfWork</param>
		/// <param name="interactiveService">Сервис пользовательских диалогов</param>
		/// <param name="navigation">Менеджер навигации</param>
		/// <param name="fileDialogService">Сервис выбора файла</param>
		/// <param name="cashFlowDdsReportRenderer">Генератор файла Excel</param>
		/// <param name="commonServices">Общие сервисы</param>
		/// <param name="cashRepository">Репозиторий кассовых документов</param>
		/// <param name="leftRightListViewModelFactory">Фабрика списка группировок</param>
		public CashFlowAnalysisViewModel(
			IUnitOfWorkFactory unitOfWorkFactory,
			IInteractiveService interactiveService,
			INavigationManager navigation,
			IFileDialogService fileDialogService,
			CashFlowDdsReportRenderer cashFlowDdsReportRenderer,
			ICommonServices commonServices,
			ICashRepository cashRepository,
			ILeftRightListViewModelFactory leftRightListViewModelFactory)
			: base(unitOfWorkFactory, interactiveService, navigation)
		{
			if(navigation is null)
			{
				throw new ArgumentNullException(nameof(navigation));
			}

			_cashFlowDdsReportRenderer = cashFlowDdsReportRenderer ?? throw new ArgumentNullException(nameof(cashFlowDdsReportRenderer));
			_fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
			_commonServices = commonServices ?? throw new ArgumentNullException(nameof(commonServices));
			_cashRepository = cashRepository ?? throw new ArgumentNullException(nameof(cashRepository));

			GroupingSelectViewModel = (leftRightListViewModelFactory ?? throw new ArgumentNullException(nameof(leftRightListViewModelFactory)))
				.CreateCashFlowAnalysisReportGroupingsConstructor();

			var now = DateTime.Now;

			StartDate = now.Date;
			EndDate = now.LatestDayTime();

			TabName = "Анализ движения денежных средств";

			GenerateDdsReportCommand = new DelegateCommand(GenerateCashFlowDdsReport, () => CanGenerateDdsReport);

			SaveReportCommand = new DelegateCommand(SaveReport, () => CanSaveReport);

			ShowDdsReportInfoCommand = new DelegateCommand(ShowCashFlowDdsReportInfo);
		}

		public DelegateCommand GenerateDdsReportCommand { get; }

		public DelegateCommand SaveReportCommand { get; }

		public DelegateCommand ShowDdsReportInfoCommand { get; }

		/// <summary>
		/// Доступные и выбранные группировки отчёта
		/// </summary>
		public CashFlowReportGroupingsViewModel GroupingSelectViewModel { get; }

		[PropertyChangedAlso(nameof(CanSaveReport))]
		public CashFlowDdsReport Report
		{
			get => _report;
			set => SetField(ref _report, value);
		}

		public bool CanGenerateDdsReport
		{
			get => _canGenerateDdsReport;
			private set => SetField(ref _canGenerateDdsReport, value);
		}

		public DateTime StartDate
		{
			get => _startDate;
			set => SetField(ref _startDate, value);
		}

		public DateTime EndDate
		{
			get => _endDate;
			set => SetField(ref _endDate, value);
		}

		public bool HideCategoriesWithoutDocuments
		{
			get => _hideCategoriesWithoutDocuments;
			set => SetField(ref _hideCategoriesWithoutDocuments, value);
		}

		public CashFlowDdsReport.ReportMode ReportMode
		{
			get => _reportMode;
			set
			{
				if(SetField(ref _reportMode, value))
				{
					if(value == CashFlowDdsReport.ReportMode.Dds)
					{
						TabName = "Анализ движения денежных средств";
					}
					else
					{
						TabName = "Анализ движения денежных расходов";
					}
				}
			}
		}

		public bool CanSaveReport => Report != null;

		public Color AccentColor => _accentColor;

		public void SaveReport()
		{
			var path = RunSaveAsDialog();

			if(string.IsNullOrWhiteSpace(path))
			{
				CanGenerateDdsReport = true;
				return;
			}

			RenderCashFlowDdsReport(Report, path);

			RunOpenDialog(path);
		}

		private string RunSaveAsDialog()
		{
			var dialogSettings = new DialogSettings
			{
				Title = "Сохранить",
				DefaultFileExtention = ".xlsx",
				FileName = GetReportFilename(),
				InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
			};

			var result = _fileDialogService.RunSaveFileDialog(dialogSettings);

			if(result.Successful)
			{
				return result.Path;
			}

			return null;
		}

		private void RenderCashFlowDdsReport(CashFlowDdsReport report, string path)
		{
			var rendered = _cashFlowDdsReportRenderer.Render(report, _accentColor);
			rendered.SaveAs(path);
		}

		private void GenerateCashFlowDdsReport()
		{
			CanGenerateDdsReport = false;

			var groupings = GroupingSelectViewModel.GetRightItems().ToArray();
			Report = CashFlowDdsReport.GenerateReport(
				UoW, _cashRepository, StartDate, EndDate, HideCategoriesWithoutDocuments, ReportMode, groupings);

			if(Report != null)
			{
				TabName = $"Анализ движения денежных средств c {Report.StartDate:dd.MM.yyyy} по {Report.EndDate:dd.MM.yyyy}";
			}

			CanGenerateDdsReport = true;
		}

		private void RunOpenDialog(string path)
		{
			if(_commonServices.InteractiveService.Question(
				"Открыть отчет?",
				"Отчет сохранен"))
			{
				Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
			}
		}

		private void ShowCashFlowDdsReportInfo()
		{
			_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Info,
				"Отчет ДДС генерируется только при наличии права \"Доступен отчет ДДС\"\n" +
				"В отчет не входят статьи, в которых установлена галочка \"Не включать в ДДС\"\n" +
				"В отчет не входят архивные статьи\n" +
				"Генерация отчета может блокировать работу программы ДВ на время генерации\n" +
				"Без выбранных группировок отчет разбит по группам статей, затем на типы операций по статьям\n" +
				"Отчет может генерироваться только при уровне вложенности статей 7 (6 вложенных друг в друга групп и статья, из-за ограничения Excel)\n" +
				"Можно выбрать до двух группировок. " +
				"Центр финансовой ответственности и центр финансовых затрат нельзя выбрать одновременно. " +
				"Порядок группировок задаёт вложенность и детализацию. При пустом списке отчёт строится по статьям.",
				"Информация по отчету ДДС");
		}

		private string GetReportFilename() => $"{TabName} от {Report.CreatedAt:yyyy-MM-dd-HH-mm}.xlsx";
	}
}
