using Core.Infrastructure;
using Edo.Transport;
using Gamma.Binding.Core;
using QS.Commands;
using QS.Dialog;
using QS.DomainModel.UoW;
using QS.Navigation;
using QS.Project.Domain;
using QS.Services;
using QS.ViewModels;
using QS.ViewModels.Control.EEVM;
using QS.ViewModels.Dialog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using Vodovoz.Core.Data.Logistics;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Interfaces.TrueMark;
using Vodovoz.Core.Domain.Permissions;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.TrueMark.TrueMarkProductCodes;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Orders;
using Vodovoz.EntityRepositories.Logistic;
using Vodovoz.EntityRepositories.Store;
using Vodovoz.EntityRepositories.TrueMark;
using Vodovoz.Filters.ViewModels;
using Vodovoz.JournalViewModels;
using Vodovoz.Models.TrueMark;
using Vodovoz.TempAdapters;
using Vodovoz.ViewModels.ViewModels.Employees;
using VodovozBusiness.Services.Edo;
using VodovozBusiness.Services.TrueMark;

namespace Vodovoz.ViewModels.TrueMark
{
	public class OrderCodesDialogViewModel : DialogViewModelBase
	{
		public OrderCodesDialogViewModel(
			int orderId,
			OrderCodesViewModel orderCodesViewModel,
			INavigationManager navigation
			) : base(navigation)
		{
			OrderCodesViewModel = orderCodesViewModel ?? throw new ArgumentNullException(nameof(orderCodesViewModel));

			Title = $"Коды ЧЗ для заказа {orderId}";

			OrderCodesViewModel.LoadForOrder(orderId);
		}

		public OrderCodesViewModel OrderCodesViewModel { get; }
	}

	public class OrderCodesViewModel : WidgetViewModelBase
	{
		private readonly IUnitOfWorkFactory _uowFactory;
		private readonly ICurrentPermissionService _currentPermissionService;
		private readonly ITrueMarkRepository _trueMarkRepository;
		private readonly IGtkTabsOpener _gtkTabsOpener;
		private readonly IClipboard _clipboard;
		private readonly TrueMarkCodeParser _trueMarkCodeParser;
		private readonly INavigationManager _navigation;
		private readonly IRouteListItemRepository _routeListItemRepository;
		private readonly ICarLoadDocumentRepository _carLoadDocumentRepository;
		private readonly ISelfDeliveryRepository _selfDeliveryRepository;
		private readonly IGenericRepository<Employee> _employeeRepository;
		private readonly ICancelledOrderTrueMarkCodesReuseService _cancelledOrderTrueMarkCodesReuseService;
		private readonly IInteractiveService _interactiveService;
		private readonly IEdoRequestCreatedEventPublisher _edoRequestCreatedEventPublisher;
		private readonly ViewModelEEVMBuilder<Order> _orderViewModelEEVMBuilder;
		private IUnitOfWork _reuseTargetOrderEntryUow;
		private int _orderId;
		private int? _edoTaskId;
		private readonly IExcessTrueMarkCodesDeletionService _excessCodesDeletionService;
		private readonly IEdoRepository _edoRepository;
		private readonly ITrueMarkCodeService _trueMarkCodeService;
		private bool _canDeleteExcessCodes;
		private int _activeCodesPage;
		private int _codesRequired;
		private int _codesProvided;
		private int _codesProvidedFromScan;
		private int _totalScannedByDriver;
		private IList<OrderCodeItemViewModel> _scannedByDriverCodesOrigin;
		private IList<OrderCodeItemViewModel> _scannedByDriverCodes;
		private IEnumerable<OrderCodeItemViewModel> _scannedByDriverCodesSelected;
		private int _totalScannedByWarehouse;
		private IList<OrderCodeItemViewModel> _scannedByWarehouseCodesOrigin;
		private IList<OrderCodeItemViewModel> _scannedByWarehouseCodes;
		private IEnumerable<OrderCodeItemViewModel> _scannedByWarehouseCodesSelected;
		private int _totalScannedBySelfdelivery;
		private IList<OrderCodeItemViewModel> _scannedBySelfdeliveryCodesOrigin;
		private IList<OrderCodeItemViewModel> _scannedBySelfdeliveryCodes;
		private IEnumerable<OrderCodeItemViewModel> _scannedBySelfdeliveryCodesSelected;
		private int _totalAddedFromPool;
		private IList<OrderCodeItemViewModel> _addedFromPoolCodesOrigin;
		private IList<OrderCodeItemViewModel> _addedFromPoolCodes;
		private IEnumerable<OrderCodeItemViewModel> _addedFromPoolCodesSelected;
		private int _totalResent;
		private IList<OrderCodeItemViewModel> _resentCodesOrigin;
		private IList<OrderCodeItemViewModel> _resentCodes;
		private IEnumerable<OrderCodeItemViewModel> _resentCodesSelected;
		private int _totalManual;
		private IList<OrderCodeItemViewModel> _manualCodesOrigin;
		private IList<OrderCodeItemViewModel> _manualCodes;
		private IEnumerable<OrderCodeItemViewModel> _manuallyAddedCodesSelected;
		private int _totalScannedStagingCodes;
		private IList<OrderCodeItemViewModel> _scannedStagingCodesOrigin;
		private IList<OrderCodeItemViewModel> _scannedStagingCodes;
		private IEnumerable<OrderCodeItemViewModel> _scannedStagingCodesSelected;
		private string _searchText;
		private bool? _isValidSearchCodeText;
		private string _manualCodeText;
		private bool _isValidManualCodeText;
		private string _parsedSearchCodeSerialNumber;
		private Order _reuseTargetOrder;
		private readonly bool _canReuseRejectedCodesFromCanceledOrder;
		private readonly bool _canAddCodeManually;
		private OrderStatus? _orderStatus;

		public OrderCodesViewModel(
			IUnitOfWorkFactory uowFactory,
			ICurrentPermissionService currentPermissionService,
			ITrueMarkRepository trueMarkRepository,
			IGtkTabsOpener gtkTabsOpener,
			IClipboard clipboard,
			TrueMarkCodeParser trueMarkCodeParser,
			INavigationManager navigation,
			IRouteListItemRepository routeListItemRepository,
			ICarLoadDocumentRepository carLoadDocumentRepository,
			ISelfDeliveryRepository selfDeliveryRepository,
			IGenericRepository<Employee> employeeRepository,
			ICancelledOrderTrueMarkCodesReuseService cancelledOrderTrueMarkCodesReuseService,
			IInteractiveService interactiveService,
			IEdoRequestCreatedEventPublisher edoRequestCreatedEventPublisher,
			ViewModelEEVMBuilder<Order> orderViewModelEEVMBuilder,
			IExcessTrueMarkCodesDeletionService excessCodesDeletionService,
			IEdoRepository edoRepository,
			ITrueMarkCodeService trueMarkCodeService,
			ITrueMarkCodeRepository trueMarkCodeRepository
			) : base()
		{
			_uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
			_currentPermissionService = currentPermissionService ?? throw new ArgumentNullException(nameof(currentPermissionService));
			_excessCodesDeletionService = excessCodesDeletionService ?? throw new ArgumentNullException(nameof(excessCodesDeletionService));
			_edoRepository = edoRepository ?? throw new ArgumentNullException(nameof(edoRepository));
			_trueMarkCodeService = trueMarkCodeService ?? throw new ArgumentNullException(nameof(trueMarkCodeService));
			_trueMarkRepository = trueMarkRepository ?? throw new ArgumentNullException(nameof(trueMarkRepository));
			_gtkTabsOpener = gtkTabsOpener ?? throw new ArgumentNullException(nameof(gtkTabsOpener));
			_clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
			_trueMarkCodeParser = trueMarkCodeParser ?? throw new ArgumentNullException(nameof(trueMarkCodeParser));
			_navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
			_routeListItemRepository = routeListItemRepository ?? throw new ArgumentNullException(nameof(routeListItemRepository));
			_carLoadDocumentRepository = carLoadDocumentRepository ?? throw new ArgumentNullException(nameof(carLoadDocumentRepository));
			_selfDeliveryRepository = selfDeliveryRepository ?? throw new ArgumentNullException(nameof(selfDeliveryRepository));
			_employeeRepository = employeeRepository ?? throw new ArgumentNullException(nameof(employeeRepository));
			_cancelledOrderTrueMarkCodesReuseService = cancelledOrderTrueMarkCodesReuseService
				?? throw new ArgumentNullException(nameof(cancelledOrderTrueMarkCodesReuseService));
			_interactiveService = interactiveService ?? throw new ArgumentNullException(nameof(interactiveService));
			_edoRequestCreatedEventPublisher = edoRequestCreatedEventPublisher
				?? throw new ArgumentNullException(nameof(edoRequestCreatedEventPublisher));
			_orderViewModelEEVMBuilder = orderViewModelEEVMBuilder ?? throw new ArgumentNullException(nameof(orderViewModelEEVMBuilder));
			_scannedByDriverCodes = new List<OrderCodeItemViewModel>();
			_scannedByDriverCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			_scannedByWarehouseCodes = new List<OrderCodeItemViewModel>();
			_scannedByWarehouseCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			_scannedBySelfdeliveryCodes = new List<OrderCodeItemViewModel>();
			_scannedBySelfdeliveryCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			_addedFromPoolCodes = new List<OrderCodeItemViewModel>();
			_addedFromPoolCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			_resentCodes = new List<OrderCodeItemViewModel>();
			_resentCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			_manualCodes = new List<OrderCodeItemViewModel>();
			_manuallyAddedCodesSelected = new List<OrderCodeItemViewModel>();
			_scannedStagingCodes = new List<OrderCodeItemViewModel>();
			_scannedStagingCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();

			_canReuseRejectedCodesFromCanceledOrder = _currentPermissionService.ValidatePresetPermission(
					OrderPermissions.CanReuseRejectedCodesFromCanceledOrder
			);

			_canAddCodeManually = _currentPermissionService.ValidatePresetPermission(
					OrderPermissions.CanAddCodesToOrderManually
			);

			CreateCommands();
		}

		public ICommand RefreshCommand { get; private set; }
		/// <summary>Удаляет выбранные лишние коды из документа с возвратом в пул.</summary>
		public ICommand DeleteExcessCodesCommand { get; private set; }

		/// <summary>Доступность удаления для текущего документа и пользователя.</summary>
		public virtual bool CanDeleteExcessCodes
		{
			get => _canDeleteExcessCodes;
			private set => SetField(ref _canDeleteExcessCodes, value);
		}

		/// <summary>Выбранная вкладка источника кодов.</summary>
		public virtual int ActiveCodesPage
		{
			get => _activeCodesPage;
			set => SetField(ref _activeCodesPage, value);
		}
		public ICommand CopyDriverSourceCodesCommand { get; private set; }
		public ICommand CopyDriverResultCodesCommand { get; private set; }
		public ICommand CopyWarehouseSourceCodesCommand { get; private set; }
		public ICommand CopyWarehouseResultCodesCommand { get; private set; }
		public ICommand CopySelfdeliverySourceCodesCommand { get; private set; }
		public ICommand CopySelfdeliveryResultCodesCommand { get; private set; }
		public ICommand CopyPoolCodesCommand { get; private set; }
		public ICommand CopyResentSourceCodesCommand { get; private set; }
		public ICommand CopyResentResultCodesCommand { get; private set; }
		public ICommand CopyManuallyAddedSourceCodesCommand { get; private set; }
		public ICommand CopyManuallyAddedResultCodesCommand { get; private set; }
		public ICommand CopyStagingCodesCommand { get; private set; }
		public ICommand OpenRouteListCommand { get; private set; }
		public ICommand OpenCarLoadDocumentCommand { get; private set; }
		public ICommand OpenSelfdeliveryDocumentCommand { get; private set; }
		public ICommand OpenFromDriverAuthorCommand { get; private set; }
		public ICommand OpenFromWarehouseAuthorCommand { get; private set; }
		public ICommand OpenFromSelfdeliveryAuthorCommand { get; private set; }
		public ICommand ReuseRejectedCodesCommand { get; private set; }

		/// <summary>
		/// ViewModel поля выбора заказа, в который нужно перенести отклоненные коды.
		/// </summary>
		public IEntityEntryViewModel ReuseTargetOrderViewModel { get; private set; }

		public virtual int OrderId
		{
			get => _orderId;
			private set => SetField(ref _orderId, value);
		}

		public virtual int CodesRequired
		{
			get => _codesRequired;
			set => SetField(ref _codesRequired, value);
		}

		public virtual int CodesProvided
		{
			get => _codesProvided;
			set => SetField(ref _codesProvided, value);
		}

		public virtual int CodesProvidedFromScan
		{
			get => _codesProvidedFromScan;
			set => SetField(ref _codesProvidedFromScan, value);
		}

		public virtual int TotalScannedByDriver
		{
			get => _totalScannedByDriver;
			set => SetField(ref _totalScannedByDriver, value);
		}

		public virtual IList<OrderCodeItemViewModel> ScannedByDriverCodes
		{
			get => _scannedByDriverCodes;
			set => SetField(ref _scannedByDriverCodes, value);
		}

		public virtual IEnumerable<OrderCodeItemViewModel> ScannedByDriverCodesSelected
		{
			get => _scannedByDriverCodesSelected;
			set => SetField(ref _scannedByDriverCodesSelected, value);
		}

		public virtual int TotalScannedByWarehouse
		{
			get => _totalScannedByWarehouse;
			set => SetField(ref _totalScannedByWarehouse, value);
		}

		public virtual IList<OrderCodeItemViewModel> ScannedByWarehouseCodes
		{
			get => _scannedByWarehouseCodes;
			set => SetField(ref _scannedByWarehouseCodes, value);
		}

		public virtual IEnumerable<OrderCodeItemViewModel> ScannedByWarehouseCodesSelected
		{
			get => _scannedByWarehouseCodesSelected;
			set => SetField(ref _scannedByWarehouseCodesSelected, value);
		}

		public virtual int TotalScannedBySelfdelivery
		{
			get => _totalScannedBySelfdelivery;
			set => SetField(ref _totalScannedBySelfdelivery, value);
		}

		public virtual IList<OrderCodeItemViewModel> ScannedBySelfdeliveryCodes
		{
			get => _scannedBySelfdeliveryCodes;
			set => SetField(ref _scannedBySelfdeliveryCodes, value);
		}

		public virtual IEnumerable<OrderCodeItemViewModel> ScannedBySelfdeliveryCodesSelected
		{
			get => _scannedBySelfdeliveryCodesSelected;
			set => SetField(ref _scannedBySelfdeliveryCodesSelected, value);
		}

		public virtual int TotalAddedFromPool
		{
			get => _totalAddedFromPool;
			set => SetField(ref _totalAddedFromPool, value);
		}

		public virtual IList<OrderCodeItemViewModel> AddedFromPoolCodes
		{
			get => _addedFromPoolCodes;
			set => SetField(ref _addedFromPoolCodes, value);
		}

		public virtual IEnumerable<OrderCodeItemViewModel> AddedFromPoolCodesSelected
		{
			get => _addedFromPoolCodesSelected;
			set => SetField(ref _addedFromPoolCodesSelected, value);
		}

		/// <summary>
		/// Количество переотправленных кодов заказа.
		/// </summary>
		public virtual int TotalResent
		{
			get => _totalResent;
			set => SetField(ref _totalResent, value);
		}

		/// <summary>
		/// Переотправленные коды с учетом фильтра поиска.
		/// </summary>
		public virtual IList<OrderCodeItemViewModel> ResentCodes
		{
			get => _resentCodes;
			set => SetField(ref _resentCodes, value);
		}

		/// <summary>
		/// Выбранные переотправленные коды.
		/// </summary>
		public virtual IEnumerable<OrderCodeItemViewModel> ResentCodesSelected
		{
			get => _resentCodesSelected;
			set => SetField(ref _resentCodesSelected, value);
		}

		/// <summary>
		/// Количество ручных кодов заказа.
		/// </summary>
		public virtual int TotalManual
		{
			get => _totalManual;
			set => SetField(ref _totalManual, value);
		}

		/// <summary>
		/// Ручные коды с учетом фильтра поиска.
		/// </summary>
		public virtual IList<OrderCodeItemViewModel> ManualCodes
		{
			get => _manualCodes;
			set => SetField(ref _manualCodes, value);
		}

		/// <summary>
		/// Выбранные ручные коды.
		/// </summary>
		public virtual IEnumerable<OrderCodeItemViewModel> ManuallyAddedCodesSelected
		{
			get => _manuallyAddedCodesSelected;
			set => SetField(ref _manuallyAddedCodesSelected, value);
		}

		public virtual int TotalScannedStagingCodes
		{
			get => _totalScannedStagingCodes;
			set => SetField(ref _totalScannedStagingCodes, value);
		}

		public virtual IList<OrderCodeItemViewModel> ScannedStagingCodes
		{
			get => _scannedStagingCodes;
			set => SetField(ref _scannedStagingCodes, value);
		}

		public virtual IEnumerable<OrderCodeItemViewModel> ScannedStagingCodesSelected
		{
			get => _scannedStagingCodesSelected;
			set => SetField(ref _scannedStagingCodesSelected, value);
		}

		public virtual string SearchText
		{
			get => _searchText;
			set
			{
				SetField(ref _searchText, value);
				FilterCodes();
			}
		}

		public virtual bool? IsValidSearchCodeText
		{
			get => _isValidSearchCodeText;
			private set => SetField(ref _isValidSearchCodeText, value);
		}

		public virtual string ParsedSearchCodeSerialNumber
		{
			get => _parsedSearchCodeSerialNumber;
			set => SetField(ref _parsedSearchCodeSerialNumber, value);
		}

		public virtual string ManualCodeText
		{
			get => _manualCodeText;
			set
			{
				SetField(ref _manualCodeText, value);
				ValidateManualCode();
			}
		}

		public virtual bool IsValidManualCodeText
		{
			get => _isValidManualCodeText;
			private set => SetField(ref _isValidManualCodeText, value);
		}

		public virtual bool CanAddManualCode => IsValidManualCodeText
			&& _canAddCodeManually;

		private void ValidateManualCode()
		{
			IsValidManualCodeText = _trueMarkCodeParser.TryParse(_manualCodeText, out var _);
			AddManualCodeCommand.RaiseCanExecuteChanged();
		}

		public BusyCommand AddManualCodeCommand { get; private set; }

		private void AddManualCode()
		{
			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				var lastRequest = _edoRepository.GetLastActualFormalEdoRequest(uow, OrderId);
				if(lastRequest == null)
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"Не найден актуальный ЭДО документ",
						"Проверка кода маркировки"
					);
					return;
				}

				if(CodesProvided >= CodesRequired)
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"Данный заказ обеспечен кодами",
						"Проверка кода маркировки"
					);
					return;
				}

				if(!_trueMarkCodeParser.TryParse(_manualCodeText, out var code))
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"Введенный код имеет не корректный формат. ({_manualCodeText})",
						"Проверка кода маркировки"
					);
					return;
				}

				var stagingCodeResult = _trueMarkCodeService.CreateStagingTrueMarkCodeByScannedCodeUsingDataFromTrueMark(
					code.SourceCode,
					StagingTrueMarkCodeRelatedDocumentType.RouteListItem,
					0,
					null
				)
				.ConfigureAwait(false)
				.GetAwaiter()
				.GetResult();


				if(!stagingCodeResult.IsSuccess)
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"Не удалось проверить код. {string.Join(", ", stagingCodeResult.Errors.Select(x => x.Message))}",
						"Проверка кода маркировки"
					);
					return;
				}

				var inMemmoryStagingCode = stagingCodeResult.Value;

				var usedProductCodes = _trueMarkRepository.GetUsedTrueMarkProductCodeByStagingTrueMarkCode(
					uow,
					inMemmoryStagingCode,
					new CancellationToken()
				)
					.ConfigureAwait(false)
					.GetAwaiter()
					.GetResult();

				if(usedProductCodes.Any())
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"Код уже используется в другом заказе",
						"Проверка кода маркировки"
					);
					return;
				}

				var trueMarkAnyCodesResult = _trueMarkCodeService.CreateTrueMarkAnyCodesFromStagingCodes(uow, new[] { inMemmoryStagingCode })
					.ConfigureAwait(false)
					.GetAwaiter()
					.GetResult();

				if(!trueMarkAnyCodesResult.IsSuccess)
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"Не удалось проверить код. {string.Join(", ", trueMarkAnyCodesResult.Errors.Select(x => x.Message))}",
						"Проверка кода маркировки"
					);
					return;
				}

				var gtinsInOrder = _edoRepository.GetGtinsInOrder(uow, OrderId);
				if(!gtinsInOrder.Contains(code.Gtin))
				{
					_interactiveService.ShowMessage(
						ImportanceLevel.Warning,
						$"В заказе нет товаров с GTIN {code.Gtin}.",
						"Проверка кода маркировки"
					);
					return;
				}

				var trueMarkAnyCodes = trueMarkAnyCodesResult.Value;
				foreach(var trueMarkAnyCode in trueMarkAnyCodes)
				{
					IEnumerable<TrueMarkAnyCode> matchedCodes = trueMarkAnyCode.Match(
						transportCode => matchedCodes = transportCode.GetAllCodes(),
						groupCode => matchedCodes = groupCode.GetAllCodes(),
						identificationCode => new TrueMarkAnyCode[] { identificationCode }
					).ToList();

					trueMarkAnyCode.Match(
						transportCode =>
						{
							if(transportCode.Id == 0)
							{
								uow.Save(transportCode);
							}

							return true;
						},
						groupCode =>
						{
							if(groupCode.Id == 0)
							{
								uow.Save(groupCode);
							}

							return true;
						},
						identificationCode =>
						{
							if(identificationCode.Id == 0)
							{
								uow.Save(identificationCode);
							}

							var productCode = new ManualTrueMarkProductCode
							{
								CustomerEdoRequest = lastRequest,
								SourceCode = identificationCode,
								SourceCodeStatus = SourceProductCodeStatus.New,
							};

							uow.Save(productCode);
							AddCodeToEdoTask(uow, lastRequest, productCode);

							return true;
						}
					);
				}

				uow.Commit();
				Reload();
			}
		}

		/// <summary>
		/// Добавляет только что сохраненный вручную код в состав актуальной задачи ЭДО.
		/// </summary>
		private static void AddCodeToEdoTask(IUnitOfWork uow, FormalEdoRequest request, TrueMarkProductCode productCode)
		{
			var task = request.Task;

			if(task is null)
			{
				return;
			}

			var sourceCodeId = productCode.SourceCode?.Id;

			var alreadyInTask = task.Items.Any(x => x.ProductCode != null
				&& x.ProductCode.SourceCode != null
				&& x.ProductCode.SourceCode.Id == sourceCodeId);

			if(alreadyInTask)
			{
				return;
			}

			var taskItem = new EdoTaskItem
			{
				CustomerEdoTask = task,
				ProductCode = productCode
			};

			task.Items.Add(taskItem);
			uow.Save(taskItem);
		}

		/// <summary>
		/// Заказ, в который нужно перенести отклоненные коды текущего отмененного заказа.
		/// </summary>
		public virtual Order ReuseTargetOrder
		{
			get => _reuseTargetOrder;
			set
			{
				if(SetField(ref _reuseTargetOrder, value))
				{
					OnPropertyChanged(nameof(CanMoveRejectedCodesToOrder));
				}
			}
		}

		/// <summary>
		/// Доступность переноса отклоненных кодов в выбранный заказ.
		/// </summary>
		public virtual bool CanMoveRejectedCodesToOrder =>
			_orderStatus == OrderStatus.Canceled
			&& _edoTaskId != null
			&& _canReuseRejectedCodesFromCanceledOrder
			&& OrderId > 0
			&& ReuseTargetOrder?.Id > 0
			&& ReuseTargetOrder.Id != OrderId;

		/// <summary>
		/// Доступность переноса выборочных кодов в выбранный заказ.
		/// </summary>
		public virtual bool CanMoveSelectedCodesToOrder =>
			CanMoveRejectedCodesToOrder
			&& _edoTaskId != null
			&& OrderId > 0
			&& ReuseTargetOrder?.Id > 0
			&& ReuseTargetOrder.Id != OrderId;

		/// <summary>
		/// Настраивает поле выбора заказа-получателя для переноса отклоненных кодов.
		/// </summary>
		/// <param name="parentDialogViewModel">Родительский диалог для открытия журнала выбора заказа.</param>
		public void ConfigureReuseTargetOrderEntry(DialogViewModelBase parentDialogViewModel)
		{
			if(ReuseTargetOrderViewModel != null)
			{
				return;
			}

			_reuseTargetOrderEntryUow = _uowFactory.CreateWithoutRoot();

			var reuseTargetOrderViewModel = _orderViewModelEEVMBuilder
				.SetUnitOfWork(_reuseTargetOrderEntryUow)
				.SetViewModel(parentDialogViewModel)
				.ForProperty(this, x => x.ReuseTargetOrder)
				.UseViewModelJournalAndAutocompleter<OrderJournalViewModel, OrderJournalFilterViewModel>(
					filter =>
					{
						filter.RestrictHideService = true;
						filter.ExceptIds = new[] { OrderId };
					})
				.Finish();

			ConfigureReuseTargetOrderEntry(reuseTargetOrderViewModel);
		}

		/// <summary>
		/// Настраивает поле выбора заказа-получателя готовой моделью поля выбора.
		/// </summary>
		/// <param name="reuseTargetOrderViewModel">Модель поля выбора заказа-получателя.</param>
		public void ConfigureReuseTargetOrderEntry(IEntityEntryViewModel reuseTargetOrderViewModel)
		{
			if(ReuseTargetOrderViewModel != null)
			{
				return;
			}

			ReuseTargetOrderViewModel = reuseTargetOrderViewModel
				?? throw new ArgumentNullException(nameof(reuseTargetOrderViewModel));

			ReuseTargetOrderViewModel.Changed += ReuseTargetOrderViewModelChanged;
				
		}

		private void ReuseTargetOrderViewModelChanged(object sender, EventArgs e)
		{
			OnPropertyChanged(nameof(CanMoveRejectedCodesToOrder));
		}

		/// <summary>
		/// Освобождает ресурсы поля выбора заказа-получателя.
		/// </summary>
		public void DisposeReuseTargetOrderEntry()
		{
			if(ReuseTargetOrderViewModel is IDisposable disposableReuseTargetOrderViewModel)
			{
				disposableReuseTargetOrderViewModel.Dispose();
			}

			ReuseTargetOrderViewModel = null;
			_reuseTargetOrderEntryUow?.Dispose();
			_reuseTargetOrderEntryUow = null;
		}

		private void CreateCommands()
		{
			var deleteCommand = new DelegateCommand(DeleteExcessCodes,
				() => CanDeleteExcessCodes && GetSelectedProductCodeIds().Any());
			deleteCommand.CanExecuteChangedWith(this,
				x => x.CanDeleteExcessCodes,
				x => x.ActiveCodesPage,
				x => x.ScannedByDriverCodesSelected,
				x => x.ScannedByWarehouseCodesSelected,
				x => x.ScannedBySelfdeliveryCodesSelected,
				x => x.AddedFromPoolCodesSelected,
				x => x.ResentCodesSelected);
			DeleteExcessCodesCommand = deleteCommand;
			RefreshCommand = new DelegateCommand(Reload);

			// Copy driver codes
			var copyDriverSourceCodesCommand = new DelegateCommand(
				() => CopySourceCodesToClipboard(ScannedByDriverCodesSelected),
				() => ScannedByDriverCodesSelected.Any()
			);
			copyDriverSourceCodesCommand.CanExecuteChangedWith(this, x => x.ScannedByDriverCodesSelected);
			CopyDriverSourceCodesCommand = copyDriverSourceCodesCommand;

			var copyDriverResultCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(ScannedByDriverCodesSelected),
				() => ScannedByDriverCodesSelected.Any()
			);
			copyDriverSourceCodesCommand.CanExecuteChangedWith(this, x => x.ScannedByDriverCodesSelected);
			CopyDriverResultCodesCommand = copyDriverResultCodesCommand;

			//Copy warehouse codes
			var copyWarehouseSourceCodesCommand = new DelegateCommand(
				() => CopySourceCodesToClipboard(ScannedByWarehouseCodesSelected),
				() => ScannedByWarehouseCodesSelected.Any()
			);
			copyWarehouseSourceCodesCommand.CanExecuteChangedWith(this, x => x.ScannedByWarehouseCodesSelected);
			CopyWarehouseSourceCodesCommand = copyWarehouseSourceCodesCommand;

			var copyWarehouseResultCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(ScannedByWarehouseCodesSelected),
				() => ScannedByWarehouseCodesSelected.Any()
			);
			copyWarehouseResultCodesCommand.CanExecuteChangedWith(this, x => x.ScannedByWarehouseCodesSelected);
			CopyWarehouseResultCodesCommand = copyWarehouseResultCodesCommand;

			//Copy selfdelivery codes
			var copySelfdeliverySourceCodesCommand = new DelegateCommand(
				() => CopySourceCodesToClipboard(ScannedBySelfdeliveryCodesSelected),
				() => ScannedBySelfdeliveryCodesSelected.Any()
			);
			copySelfdeliverySourceCodesCommand.CanExecuteChangedWith(this, x => x.ScannedBySelfdeliveryCodesSelected);
			CopySelfdeliverySourceCodesCommand = copySelfdeliverySourceCodesCommand;

			var copySelfdeliveryResultCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(ScannedBySelfdeliveryCodesSelected),
				() => ScannedBySelfdeliveryCodesSelected.Any()
			);
			copySelfdeliveryResultCodesCommand.CanExecuteChangedWith(this, x => x.ScannedBySelfdeliveryCodesSelected);
			CopySelfdeliveryResultCodesCommand = copySelfdeliveryResultCodesCommand;

			//Copy pool codes
			var copyPoolCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(AddedFromPoolCodesSelected),
				() => AddedFromPoolCodesSelected.Any()
			);
			copyPoolCodesCommand.CanExecuteChangedWith(this, x => x.AddedFromPoolCodesSelected);
			CopyPoolCodesCommand = copyPoolCodesCommand;

			var copyResentSourceCodesCommand = new DelegateCommand(
				() => CopySourceCodesToClipboard(ResentCodesSelected),
				() => ResentCodesSelected.Any());
			copyResentSourceCodesCommand.CanExecuteChangedWith(this, x => x.ResentCodesSelected);
			CopyResentSourceCodesCommand = copyResentSourceCodesCommand;

			var copyResentResultCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(ResentCodesSelected),
				() => ResentCodesSelected.Any());
			copyResentResultCodesCommand.CanExecuteChangedWith(this, x => x.ResentCodesSelected);
			CopyResentResultCodesCommand = copyResentResultCodesCommand;

			var copyManuallyAddedSourceCodesCommand = new DelegateCommand(
				() => CopySourceCodesToClipboard(ManuallyAddedCodesSelected),
				() => ManuallyAddedCodesSelected.Any());
			copyManuallyAddedSourceCodesCommand.CanExecuteChangedWith(this, x => x.ManuallyAddedCodesSelected);
			CopyManuallyAddedSourceCodesCommand = copyManuallyAddedSourceCodesCommand;

			var copyManuallyAddedResultCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(ManuallyAddedCodesSelected),
				() => ManuallyAddedCodesSelected.Any());
			copyManuallyAddedResultCodesCommand.CanExecuteChangedWith(this, x => x.ManuallyAddedCodesSelected);
			CopyManuallyAddedResultCodesCommand = copyManuallyAddedResultCodesCommand;

			//Copy staging codes
			var copyStagingCodesCommand = new DelegateCommand(
				() => CopyResultCodesToClipboard(ScannedStagingCodesSelected),
				() => ScannedStagingCodesSelected.Any()
			);
			copyStagingCodesCommand.CanExecuteChangedWith(this, x => x.ScannedStagingCodesSelected);
			CopyStagingCodesCommand = copyStagingCodesCommand;

			//Open documents
			var openRouteListCommand = new DelegateCommand(
				() => OpenRouteList(),
				() => OnlyOneSelected(ScannedByDriverCodesSelected)
			);
			openRouteListCommand.CanExecuteChangedWith(this, x => x.ScannedByDriverCodesSelected);
			OpenRouteListCommand = openRouteListCommand;

			var openCarLoadDocumentCommand = new DelegateCommand(
				() => OpenCarLoadDocument(),
				() => OnlyOneSelected(ScannedByWarehouseCodesSelected)
			);
			openCarLoadDocumentCommand.CanExecuteChangedWith(this, x => x.ScannedByWarehouseCodesSelected);
			OpenCarLoadDocumentCommand = openCarLoadDocumentCommand;

			var openSelfdeliveryDocumentCommand = new DelegateCommand(
				() => OpenSelfdeliveryDocument(),
				() => OnlyOneSelected(ScannedBySelfdeliveryCodesSelected)
			);
			openSelfdeliveryDocumentCommand.CanExecuteChangedWith(this, x => x.ScannedBySelfdeliveryCodesSelected);
			OpenSelfdeliveryDocumentCommand = openSelfdeliveryDocumentCommand;

			//Open authors
			var openFromDriverAuthorCommand = new DelegateCommand(
				() => OpenAuthor(ScannedByDriverCodesSelected),
				() => OnlyOneSelected(ScannedByDriverCodesSelected)
			);
			openFromDriverAuthorCommand.CanExecuteChangedWith(this, x => x.ScannedByDriverCodesSelected);
			OpenFromDriverAuthorCommand = openFromDriverAuthorCommand;

			var openFromWarehouseAuthorCommand = new DelegateCommand(
				() => OpenAuthor(ScannedByWarehouseCodesSelected),
				() => OnlyOneSelected(ScannedByWarehouseCodesSelected)
			);
			openFromWarehouseAuthorCommand.CanExecuteChangedWith(this, x => x.ScannedByWarehouseCodesSelected);
			OpenFromWarehouseAuthorCommand = openFromWarehouseAuthorCommand;

			var openFromSelfdeliveryAuthorCommand = new DelegateCommand(
				() => OpenAuthor(ScannedBySelfdeliveryCodesSelected),
				() => OnlyOneSelected(ScannedBySelfdeliveryCodesSelected)
			);
			openFromSelfdeliveryAuthorCommand.CanExecuteChangedWith(this, x => x.ScannedBySelfdeliveryCodesSelected);
			OpenFromSelfdeliveryAuthorCommand = openFromSelfdeliveryAuthorCommand;

			var reuseRejectedCodesCommand = new DelegateCommand(
				ReuseRejectedCodes,
				() => CanMoveRejectedCodesToOrder);
			reuseRejectedCodesCommand.CanExecuteChangedWith(
				this,
				x => x.OrderId,
				x => x.ReuseTargetOrder,
				x => x.CanMoveRejectedCodesToOrder);
			ReuseRejectedCodesCommand = reuseRejectedCodesCommand;

			AddManualCodeCommand = new BusyCommand(
				"Добавить",
				() => AddManualCode(),
				() => CanAddManualCode
			);
		}

		private void Reload()
		{
			CanDeleteExcessCodes = false;
			ScannedByDriverCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			ScannedByWarehouseCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			ScannedBySelfdeliveryCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			AddedFromPoolCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			ResentCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();
			ScannedStagingCodesSelected = Enumerable.Empty<OrderCodeItemViewModel>();

			if(_edoTaskId == 0)
			{
				_scannedByDriverCodesOrigin = new List<OrderCodeItemViewModel>();
				_scannedByWarehouseCodesOrigin = new List<OrderCodeItemViewModel>();
				_scannedBySelfdeliveryCodesOrigin = new List<OrderCodeItemViewModel>();
				_addedFromPoolCodesOrigin = new List<OrderCodeItemViewModel>();
				_resentCodesOrigin = new List<OrderCodeItemViewModel>();
				_scannedStagingCodesOrigin = new List<OrderCodeItemViewModel>();
				TotalScannedByDriver = TotalScannedByWarehouse = TotalScannedBySelfdelivery = 0;
				TotalAddedFromPool = TotalScannedStagingCodes = TotalResent = 0;
				CodesRequired = CodesProvided = CodesProvidedFromScan = 0;
				SearchText = null;
				return;
			}

			if(OrderId <= 0)
			{
				return;
			}

			using(var uow = _uowFactory.CreateWithoutRoot())
			{
				if(_edoTaskId > 0)
				{
					CanDeleteExcessCodes = _excessCodesDeletionService.CanDelete(uow.GetById<OrderEdoTask>(_edoTaskId.Value));
				}
				var order = uow.GetById<Order>(OrderId);
				_orderStatus = order?.OrderStatus;

				ReloadCodesFromDriver(uow);
				ReloadCodesFromWarehouse(uow);
				ReloadCodesFromSelfdelivery(uow);
				ReloadCodesFromPool(uow);
				ReloadResentCodes(uow);
				ReloadManualCodes(uow);
				ReloadScanndedStagingCodes(uow);

				CodesRequired = _trueMarkRepository.GetCodesRequiredByOrder(uow, OrderId);
				CodesProvidedFromScan = TotalScannedByDriver
					+ TotalScannedByWarehouse
					+ TotalScannedBySelfdelivery;

				_searchText = null;

				FilterCodes();

				OnPropertyChanged(nameof(SearchText));
				CodesProvided = CodesProvidedFromScan + TotalAddedFromPool + TotalResent + TotalManual;
				OnPropertyChanged(nameof(CanMoveRejectedCodesToOrder));
			}
		}

		private IEnumerable<int> GetSelectedProductCodeIds()
		{
			var selections = new[] { ScannedByDriverCodesSelected, ScannedByWarehouseCodesSelected,
				ScannedBySelfdeliveryCodesSelected, AddedFromPoolCodesSelected,
				Enumerable.Empty<OrderCodeItemViewModel>(), ResentCodesSelected };
			if(ActiveCodesPage < 0 || ActiveCodesPage >= selections.Length)
			{
				return Enumerable.Empty<int>();
			}
			return (selections[ActiveCodesPage] ?? Enumerable.Empty<OrderCodeItemViewModel>())
				.SelectMany(GetProductCodeIds).Distinct().ToArray();
		}

		private static IEnumerable<int> GetProductCodeIds(OrderCodeItemViewModel row)
		{
			if(row.ProductCodeId > 0)
			{
				yield return row.ProductCodeId;
			}
			foreach(var id in row.Children.SelectMany(GetProductCodeIds))
			{
				yield return id;
			}
		}

		private void DeleteExcessCodes()
		{
			if(!CanDeleteExcessCodes || !_edoTaskId.HasValue)
			{
				return;
			}
			var ids = GetSelectedProductCodeIds().ToArray();
			if(ids.Length == 0 || !_interactiveService.Question(
				$"Удалить выбранные коды ({ids.Length}) из документа и вернуть их в пул?"))
			{
				return;
			}
			using(var uow = _uowFactory.CreateWithoutRoot("Удаление лишних кодов маркировки"))
			{
				var result = _excessCodesDeletionService.Delete(uow, _edoTaskId.Value, ids);
				if(result.IsFailure)
				{
					_interactiveService.ShowMessage(ImportanceLevel.Warning, result.GetErrorsString());
					return;
				}
				uow.Commit();
			}
			Reload();
			_interactiveService.ShowMessage(ImportanceLevel.Info,
				"Коды удалены из документа и возвращены в пул. Запустите переобработку задачи во вкладке ЭДО.");
		}

		private void ReuseRejectedCodes()
		{
			if(ReuseTargetOrder is null)
			{
				_interactiveService.ShowMessage(ImportanceLevel.Warning, "Выберите заказ, в который нужно перенести коды.");
				return;
			}

			var targetOrderId = ReuseTargetOrder.Id;

			using(var uow = _uowFactory.CreateWithoutRoot("Перенос отклоненных кодов ЧЗ"))
			{
				var result = _cancelledOrderTrueMarkCodesReuseService.ReuseCodes(uow, OrderId, targetOrderId);

				if(result.IsFailure)
				{
					_interactiveService.ShowMessage(ImportanceLevel.Warning, result.GetErrorsString(), "Коды не перенесены");
					return;
				}

				_edoRequestCreatedEventPublisher
					.Publish(uow, result.Value.EdoRequestId, "Перенос отклоненных кодов из отмененного заказа")
					.GetAwaiter()
					.GetResult();

				uow.Commit();

				_interactiveService.ShowMessage(
					ImportanceLevel.Info,
					$"Перенесено кодов: {result.Value.ReusedCodesCount}.",
					"Коды перенесены");

				ReuseTargetOrder = null;
				Reload();
				_navigation.OpenViewModel<OrderCodesDialogViewModel, int>(
					null,
					result.Value.TargetOrderId,
					OpenPageOptions.IgnoreHash);
			}
		}

		public void LoadForOrder(int orderId)
		{
			if(orderId <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(orderId), orderId, "Номер заказа должен быть больше нуля");
			}

			OrderId = orderId;
			_edoTaskId = null;
			Reload();
		}

		/// <summary>
		/// Загружает коды выбранной задачи ЭДО. При отсутствии задачи очищает список.
		/// </summary>
		/// <param name="orderId">Номер заказа.</param>
		/// <param name="edoTaskId">Номер задачи ЭДО или ноль, если документ не выбран.</param>
		public void LoadForDocument(int orderId, int edoTaskId)
		{
			OrderId = orderId;
			_edoTaskId = edoTaskId;
			Reload();
		}

		private void ReloadCodesFromDriver(IUnitOfWork uow)
		{
			var instanceCodes = _trueMarkRepository.GetCodesFromDriverByOrder(uow, OrderId, _edoTaskId);

			var groupCodesIds = instanceCodes
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentGroupCodeId != null)
				.Select(x => x.SourceCode.ParentGroupCodeId.Value)
				.Distinct();
			var groupCodes = _trueMarkRepository.GetGroupCodes(uow, groupCodesIds);

			var transportCodesIdsFromIndividual = instanceCodes
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentTransportCodeId != null)
				.Select(x => x.SourceCode.ParentTransportCodeId.Value);
			var transportCodesIdsFromGroups = groupCodes
				.Where(x => x.ParentTransportCodeId != null)
				.Select(x => x.ParentTransportCodeId.Value);
			var transportCodesIds = transportCodesIdsFromIndividual
				.Concat(transportCodesIdsFromGroups)
				.Distinct();
			var transportCodes = _trueMarkRepository.GetTransportCodes(uow, transportCodesIds);

			var transportItemViewModels = transportCodes
				.Select(x => new OrderCodeItemViewModel { TransportCode = x })
				.ToDictionary(x => x.TransportCode.Id);
			var groupItemViewModels = groupCodes
				.Select(x =>
				{
					var vm = new OrderCodeItemViewModel { GroupCode = x };
					if(x.ParentTransportCodeId.HasValue)
					{
						vm.Parent = transportItemViewModels[x.ParentTransportCodeId.Value];
						vm.Parent.Children.Add(vm);
					}
					return vm;
				})
				.ToDictionary(x => x.GroupCode.Id);

			_totalScannedByDriver = instanceCodes.Count();

			var routeListItemIds = instanceCodes
				.Where(x => x.RouteListItemId.HasValue)
				.Select(x => x.RouteListItemId.Value);

			var routeLists = _routeListItemRepository.GetRouteListsByRouteListItemIds(uow, routeListItemIds);

			_scannedByDriverCodesOrigin = instanceCodes.Select(x =>
			{
				var routeList = x.RouteListItemId.HasValue
					&& routeLists.TryGetValue(x.RouteListItemId.Value, out var routeListByItem)
						? routeListByItem
						: null;

				var vm = new OrderCodeItemViewModel
				{
					ProductCodeId = x.Id,
					SourceCode = x.SourceCode,
					ResultCode = x.ResultCode,
					Status = x.SourceCodeStatus,
					ReplacedFromPool = x.SourceCodeStatus == SourceProductCodeStatus.Changed,
					Problem = x.Problem,
					SourceDocumentId = routeList?.Id,
					CodeAuthorId = routeList?.Driver?.Id,
					CodeAuthor = routeList?.Driver?.FullName
				};

				if(x.SourceCode != null && x.SourceCode.ParentTransportCodeId.HasValue)
				{
					vm.Parent = transportItemViewModels[x.SourceCode.ParentTransportCodeId.Value];
					vm.Parent.Children.Add(vm);
				}

				if(x.SourceCode != null && x.SourceCode.ParentGroupCodeId.HasValue)
				{
					vm.Parent = groupItemViewModels[x.SourceCode.ParentGroupCodeId.Value];
					vm.Parent.Children.Add(vm);
				}
				return vm;
			})
			// для рекурсивной модели необходимо найти все корневые узлы
			.Where(x => x.Parent == null)
			.Concat(groupItemViewModels.Values.Where(x => x.Parent == null))
			.Concat(transportItemViewModels.Values.Where(x => x.Parent == null))
			.ToList();
		}

		private void ReloadCodesFromWarehouse(IUnitOfWork uow)
		{
			var instanceCodes = _trueMarkRepository.GetCodesFromWarehouseByOrder(uow, OrderId, _edoTaskId);

			var groupCodesIds = instanceCodes
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentGroupCodeId != null)
				.Select(x => x.SourceCode.ParentGroupCodeId.Value)
				.Distinct();
			var groupCodes = _trueMarkRepository.GetGroupCodes(uow, groupCodesIds);

			var transportCodesIdsFromIndividual = instanceCodes
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentTransportCodeId != null)
				.Select(x => x.SourceCode.ParentTransportCodeId.Value);
			var transportCodesIdsFromGroups = groupCodes
				.Where(x => x.ParentTransportCodeId != null)
				.Select(x => x.ParentTransportCodeId.Value);
			var transportCodesIds = transportCodesIdsFromIndividual
				.Concat(transportCodesIdsFromGroups)
				.Distinct();
			var transportCodes = _trueMarkRepository.GetTransportCodes(uow, transportCodesIds);

			var transportItemViewModels = transportCodes
				.Select(x => new OrderCodeItemViewModel { TransportCode = x })
				.ToDictionary(x => x.TransportCode.Id);
			var groupItemViewModels = groupCodes
				.Select(x =>
				{
					var vm = new OrderCodeItemViewModel { GroupCode = x };
					if(x.ParentTransportCodeId.HasValue)
					{
						vm.Parent = transportItemViewModels[x.ParentTransportCodeId.Value];
						vm.Parent.Children.Add(vm);
					}
					return vm;
				})
				.ToDictionary(x => x.GroupCode.Id);

			var carLoadDocumentIdsByItemId = _carLoadDocumentRepository.GetCarLoadDocumentIdsByItemIds(
				uow,
				instanceCodes.Where(x => x.CarLoadDocumentItemId.HasValue).Select(x => x.CarLoadDocumentItemId.Value));
			var carLoadDocumentIds = carLoadDocumentIdsByItemId.Values.Distinct();
			var carLoadEvents = uow.Session.QueryOver<CompletedDriverWarehouseEventProxy>()
				.WhereRestrictionOn(x => x.DocumentId).IsIn(carLoadDocumentIds.ToArray())
				.List();

			_totalScannedByWarehouse = instanceCodes.Count();
			_scannedByWarehouseCodesOrigin = instanceCodes.Select(x =>
			{
				var carLoadDocumentId = x.CarLoadDocumentItemId.HasValue
					&& carLoadDocumentIdsByItemId.TryGetValue(x.CarLoadDocumentItemId.Value, out var carLoadDocumentIdByItem)
						? carLoadDocumentIdByItem
						: (int?)null;

				var vm = new OrderCodeItemViewModel
				{
					ProductCodeId = x.Id,
					SourceCode = x.SourceCode,
					ResultCode = x.ResultCode,
					Status = x.SourceCodeStatus,
					ReplacedFromPool = x.SourceCodeStatus == SourceProductCodeStatus.Changed,
					Problem = x.Problem,
					SourceDocumentId = carLoadDocumentId
				};

				var author = carLoadEvents
					.Where(y => y.DocumentId == carLoadDocumentId)
					.FirstOrDefault()?.Employee;

				vm.CodeAuthorId = author?.Id;
				vm.CodeAuthor = author == null ? "" : author.FullName;

				if(x.SourceCode != null && x.SourceCode.ParentTransportCodeId.HasValue)
				{
					vm.Parent = transportItemViewModels[x.SourceCode.ParentTransportCodeId.Value];
					vm.Parent.Children.Add(vm);
				}

				if(x.SourceCode != null && x.SourceCode.ParentGroupCodeId.HasValue)
				{
					vm.Parent = groupItemViewModels[x.SourceCode.ParentGroupCodeId.Value];
					vm.Parent.Children.Add(vm);
				}
				return vm;
			})
			// для рекурсивной модели необходимо найти все корневые узлы
			.Where(x => x.Parent == null)
			.Concat(groupItemViewModels.Values.Where(x => x.Parent == null))
			.Concat(transportItemViewModels.Values.Where(x => x.Parent == null))
			.ToList();
		}

		private void ReloadCodesFromSelfdelivery(IUnitOfWork uow)
		{
			var instanceCodes = _trueMarkRepository.GetCodesFromSelfdeliveryByOrder(uow, OrderId, _edoTaskId);

			var groupCodesIds = instanceCodes
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentGroupCodeId != null)
				.Select(x => x.SourceCode.ParentGroupCodeId.Value)
				.Distinct();
			var groupCodes = _trueMarkRepository.GetGroupCodes(uow, groupCodesIds);

			var transportCodesIdsFromIndividual = instanceCodes
				.Where(x => x.SourceCode != null)
				.Where(x => x.SourceCode.ParentTransportCodeId != null)
				.Select(x => x.SourceCode.ParentTransportCodeId.Value);
			var transportCodesIdsFromGroups = groupCodes
				.Where(x => x.ParentTransportCodeId != null)
				.Select(x => x.ParentTransportCodeId.Value);
			var transportCodesIds = transportCodesIdsFromIndividual
				.Concat(transportCodesIdsFromGroups)
				.Distinct();
			var transportCodes = _trueMarkRepository.GetTransportCodes(uow, transportCodesIds);

			var transportItemViewModels = transportCodes
				.Select(x => new OrderCodeItemViewModel { TransportCode = x })
				.ToDictionary(x => x.TransportCode.Id);
			var groupItemViewModels = groupCodes
				.Select(x =>
				{
					var vm = new OrderCodeItemViewModel { GroupCode = x };
					if(x.ParentTransportCodeId.HasValue)
					{
						vm.Parent = transportItemViewModels[x.ParentTransportCodeId.Value];
						vm.Parent.Children.Add(vm);
					}
					return vm;
				})
				.ToDictionary(x => x.GroupCode.Id);

			var selfDeliveryDocumentsByItemId = _selfDeliveryRepository.GetSelfDeliveryDocumentsByItemIds(
				uow,
				instanceCodes.Where(x => x.SelfDeliveryDocumentItemId.HasValue).Select(x => x.SelfDeliveryDocumentItemId.Value));

			var firstItemId = instanceCodes.FirstOrDefault()?.SelfDeliveryDocumentItemId;
			var authorId = firstItemId.HasValue && selfDeliveryDocumentsByItemId.TryGetValue(firstItemId.Value, out var firstDocument)
				? firstDocument?.AuthorId
				: null;
			var author = authorId.HasValue
				? _employeeRepository.GetFirstOrDefault(uow, e => e.Id == authorId.Value)
				: null;

			_totalScannedBySelfdelivery = instanceCodes.Count();
			_scannedBySelfdeliveryCodesOrigin = instanceCodes.Select(x =>
			{
				var vm = new OrderCodeItemViewModel
				{
					ProductCodeId = x.Id,
					SourceCode = x.SourceCode,
					ResultCode = x.ResultCode,
					Status = x.SourceCodeStatus,
					ReplacedFromPool = x.SourceCodeStatus == SourceProductCodeStatus.Changed,
					Problem = x.Problem,
					SourceDocumentId = x.SelfDeliveryDocumentItemId.HasValue
						&& selfDeliveryDocumentsByItemId.TryGetValue(x.SelfDeliveryDocumentItemId.Value, out var selfDeliveryDocument)
							? selfDeliveryDocument.Id
							: (int?)null,
					CodeAuthorId = authorId,
					CodeAuthor = author?.FullName
				};

				if(x.SourceCode != null && x.SourceCode.ParentTransportCodeId.HasValue)
				{
					vm.Parent = transportItemViewModels[x.SourceCode.ParentTransportCodeId.Value];
					vm.Parent.Children.Add(vm);
				}

				if(x.SourceCode != null && x.SourceCode.ParentGroupCodeId.HasValue)
				{
					vm.Parent = groupItemViewModels[x.SourceCode.ParentGroupCodeId.Value];
					vm.Parent.Children.Add(vm);
				}
				return vm;
			})
			// для рекурсивной модели необходимо найти все корневые узлы
			.Where(x => x.Parent == null)
			.Concat(groupItemViewModels.Values.Where(x => x.Parent == null))
			.Concat(transportItemViewModels.Values.Where(x => x.Parent == null))
			.ToList();
		}

		private void ReloadResentCodes(IUnitOfWork uow)
		{
			_resentCodesOrigin = _trueMarkRepository.GetResentCodesByOrder(uow, OrderId, _edoTaskId)
				.Select(x => new OrderCodeItemViewModel
				{
					ProductCodeId = x.Id,
					SourceCode = x.SourceCode,
					ResultCode = x.ResultCode,
					Status = x.SourceCodeStatus,
					Problem = x.Problem
				}).ToList();
			TotalResent = _resentCodesOrigin.Count;
		}

		private void ReloadManualCodes(IUnitOfWork uow)
		{
			_manualCodesOrigin = _trueMarkRepository.GetManualCodesByOrder(uow, OrderId)
				.Select(x => new OrderCodeItemViewModel
				{
					SourceCode = x.SourceCode,
					ResultCode = x.ResultCode,
					Status = x.SourceCodeStatus,
					Problem = x.Problem
				}).ToList();
			TotalManual = _manualCodesOrigin.Count;
		}

		private void ReloadCodesFromPool(IUnitOfWork uow)
		{
			var poolCodes = _trueMarkRepository.GetCodesFromPoolByOrder(uow, OrderId, _edoTaskId);
			var unscannedReason = _routeListItemRepository.GetUnscannedCodesReason(uow, OrderId);
			_totalAddedFromPool = poolCodes.Count();

			if(poolCodes.Any())
			{
				_addedFromPoolCodesOrigin = poolCodes.Select(x => new OrderCodeItemViewModel
				{
					ProductCodeId = x.Id,
					SourceCode = x.SourceCode,
					ResultCode = x.ResultCode,					
					Status = x.SourceCodeStatus,
					ReplacedFromPool = true,
					Problem = x.Problem,
					UnscannedCodesReason = unscannedReason
				}).ToList();
			}
			else
			{
				if(!_edoTaskId.HasValue && !string.IsNullOrWhiteSpace(unscannedReason))
				{
					_addedFromPoolCodesOrigin = new List<OrderCodeItemViewModel>
					{
						new OrderCodeItemViewModel
						{
							UnscannedCodesReason = unscannedReason
						}
					};
				}
				else
				{
					_addedFromPoolCodesOrigin = new List<OrderCodeItemViewModel>();
				}
			}
		}

		private void ReloadScanndedStagingCodes(IUnitOfWork uow)
		{
			if(_edoTaskId.HasValue)
			{
				TotalScannedStagingCodes = 0;
				_scannedStagingCodesOrigin = new List<OrderCodeItemViewModel>();
				return;
			}

			var stagingTrueMarkCodes = _trueMarkRepository.GetAllStagingCodesByOrderId(uow, OrderId);
			TotalScannedStagingCodes = stagingTrueMarkCodes.Where(x => x.IsIdentification).Count();
			var allCodes =
				stagingTrueMarkCodes
				.Select(x => new OrderCodeItemViewModel
				{
					StagingTrueMarkCode = x
				}).ToList();

			foreach(var code in allCodes)
			{
				if(code.StagingTrueMarkCode.ParentCodeId.HasValue)
				{
					code.Parent = allCodes.FirstOrDefault(x => x.StagingTrueMarkCode.Id == code.StagingTrueMarkCode.ParentCodeId.Value);
				}

				var children = allCodes
					.Where(x => x.StagingTrueMarkCode.ParentCodeId != null && x.StagingTrueMarkCode.ParentCodeId == code.StagingTrueMarkCode.Id);

				code.Children = children.ToList();
			}

			_scannedStagingCodesOrigin = allCodes.Where(x => x.Parent == null).ToList();
		}

		private void FilterCodes()
		{
			if(SearchText.IsNullOrWhiteSpace())
			{
				ParsedSearchCodeSerialNumber = null;
				IsValidSearchCodeText = null;

				_scannedBySelfdeliveryCodes = _scannedBySelfdeliveryCodesOrigin;
				_scannedByWarehouseCodes = _scannedByWarehouseCodesOrigin;
				_scannedByDriverCodes = _scannedByDriverCodesOrigin;
				_addedFromPoolCodes = _addedFromPoolCodesOrigin;
				_resentCodes = _resentCodesOrigin;
				_manualCodes = _manualCodesOrigin;
				_scannedStagingCodes = _scannedStagingCodesOrigin;
			}
			else if(_trueMarkCodeParser.TryParse(SearchText, out var parsedCode))
			{
				ApplyCodeFilter(parsedCode);
			}
			else if(_trueMarkCodeParser.IsTransportCode(SearchText))
			{
				ParsedSearchCodeSerialNumber = SearchText;
				IsValidSearchCodeText = true;
				FilterDriverCodes(SearchText);
				FilterWarehouseCodes(SearchText);
				FilterSelfdeliveryCodes(SearchText);
				FilterPoolCodes(SearchText);
				_resentCodes = _resentCodesOrigin.Where(x => CodeMatched(x, SearchText)).ToList();
				_manualCodes = _manualCodesOrigin.Where(x => CodeMatched(x, SearchText)).ToList();
			}
			else if(_trueMarkCodeParser.FuzzyParse(SearchText, out var fuzzyCode))
			{
				ApplyCodeFilter(fuzzyCode);
			}
			else
			{
				CleanCodesFilter();
				ParsedSearchCodeSerialNumber = null;
				IsValidSearchCodeText = false;

				_scannedBySelfdeliveryCodes = _scannedBySelfdeliveryCodesOrigin;
				_scannedByWarehouseCodes = _scannedByWarehouseCodesOrigin;
				_scannedByDriverCodes = _scannedByDriverCodesOrigin;
				_addedFromPoolCodes = _addedFromPoolCodesOrigin;
				_resentCodes = _resentCodesOrigin;
				_manualCodes = _manualCodesOrigin;
				_scannedStagingCodes = _scannedStagingCodesOrigin;
			}

			OnPropertyChanged(nameof(TotalScannedByDriver));
			OnPropertyChanged(nameof(ScannedByDriverCodes));
			OnPropertyChanged(nameof(TotalScannedByWarehouse));
			OnPropertyChanged(nameof(ScannedByWarehouseCodes));
			OnPropertyChanged(nameof(TotalScannedBySelfdelivery));
			OnPropertyChanged(nameof(ScannedBySelfdeliveryCodes));
			OnPropertyChanged(nameof(TotalAddedFromPool));
			OnPropertyChanged(nameof(AddedFromPoolCodes));
			OnPropertyChanged(nameof(ResentCodes));
			OnPropertyChanged(nameof(ManualCodes));
			OnPropertyChanged(nameof(ScannedStagingCodes));
		}

		private void ApplyCodeFilter(ITrueMarkCode parsedCode)
		{
			ParsedSearchCodeSerialNumber = parsedCode.SerialNumber;
			IsValidSearchCodeText = true;
			FilterDriverCodes(parsedCode);
			FilterWarehouseCodes(parsedCode);
			FilterSelfdeliveryCodes(parsedCode);
			FilterPoolCodes(parsedCode);
			_resentCodes = _resentCodesOrigin.Where(x => CodeMatched(x, parsedCode)).ToList();
			_manualCodes = _manualCodesOrigin.Where(x => CodeMatched(x, parsedCode)).ToList();
			FilterStagingCodes(parsedCode);
		}

		private void FilterDriverCodes(ITrueMarkCode code)
		{
			var filteredCodes = _scannedByDriverCodesOrigin.Where(x => CodeMatched(x, code));
			_scannedByDriverCodes = filteredCodes.ToList();
		}

		private void FilterDriverCodes(string transportCode)
		{
			var filteredCodes = _scannedByDriverCodesOrigin.Where(x => CodeMatched(x, transportCode));
			_scannedByDriverCodes = filteredCodes.ToList();
		}

		private void FilterWarehouseCodes(ITrueMarkCode code)
		{
			var filteredCodes = _scannedByWarehouseCodesOrigin.Where(x => CodeMatched(x, code));
			_scannedByWarehouseCodes = filteredCodes.ToList();
		}

		private void FilterWarehouseCodes(string transportCode)
		{
			var filteredCodes = _scannedByWarehouseCodesOrigin.Where(x => CodeMatched(x, transportCode));
			_scannedByWarehouseCodes = filteredCodes.ToList();
		}

		private void FilterSelfdeliveryCodes(ITrueMarkCode code)
		{
			var filteredCodes = _scannedBySelfdeliveryCodesOrigin.Where(x => CodeMatched(x, code));
			_scannedBySelfdeliveryCodes = filteredCodes.ToList();
		}

		private void FilterSelfdeliveryCodes(string transportCode)
		{
			var filteredCodes = _scannedBySelfdeliveryCodesOrigin.Where(x => CodeMatched(x, transportCode));
			_scannedBySelfdeliveryCodes = filteredCodes.ToList();
		}

		private void FilterPoolCodes(ITrueMarkCode code)
		{
			var filteredCodes = _addedFromPoolCodesOrigin.Where(x => CodeMatched(x, code));
			_addedFromPoolCodes = filteredCodes.ToList();
		}

		private void FilterStagingCodes(ITrueMarkCode code)
		{
			var filteredCodes = _scannedStagingCodesOrigin.Where(x => CodeMatched(x, code));
			_scannedStagingCodes = filteredCodes.ToList();
		}

		private void FilterPoolCodes(string transportCode)
		{
			var filteredCodes = _addedFromPoolCodesOrigin.Where(x => CodeMatched(x, transportCode));
			_addedFromPoolCodes = filteredCodes.ToList();
		}

		private bool CodeMatched(OrderCodeItemViewModel codeItem, ITrueMarkCode desiredCode)
		{
			if(codeItem.SourceCode != null && codeItem.SourceCode.SerialNumber == desiredCode.SerialNumber)
			{
				return true;
			}

			if(codeItem.ResultCode != null && codeItem.ResultCode.SerialNumber == desiredCode.SerialNumber)
			{
				return true;
			}

			if(codeItem.GroupCode != null && codeItem.GroupCode.SerialNumber == desiredCode.SerialNumber)
			{
				return true;
			}

			if(codeItem.StagingTrueMarkCode != null && codeItem.StagingTrueMarkCode.SerialNumber == desiredCode.SerialNumber)
			{
				return true;
			}

			if(codeItem.Children.Any(x => CodeMatched(x, desiredCode)))
			{
				return true;
			}

			return false;
		}

		private bool CodeMatched(OrderCodeItemViewModel codeItem, string transportCode)
		{
			if(codeItem.TransportCode != null)
			{
				if(codeItem.TransportCode.RawCode == transportCode)
				{
					return true;
				}

				if(codeItem.TransportCode.RawCode.Length > transportCode.Length)
				{
					return codeItem.TransportCode.RawCode.Remove(0, 2) == transportCode;
				}
				else
				{
					return codeItem.TransportCode.RawCode == transportCode.Remove(0, 2);
				}
			}

			if(codeItem.Children.Any(x => CodeMatched(x, transportCode)))
			{
				return true;
			}

			return false;
		}

		private void CleanCodesFilter()
		{
			_scannedByDriverCodes = _scannedByDriverCodesOrigin;
			_scannedByWarehouseCodes = _scannedByWarehouseCodesOrigin;
			_scannedBySelfdeliveryCodes = _scannedBySelfdeliveryCodesOrigin;
			_addedFromPoolCodes = _addedFromPoolCodesOrigin;
			_resentCodes = _resentCodesOrigin;
			_manualCodes = _manualCodesOrigin;
			_scannedStagingCodes = _scannedStagingCodesOrigin;
		}

		private void CopySourceCodesToClipboard(IEnumerable<OrderCodeItemViewModel> codes)
		{
			CopyCodesToClipboard(codes.Select(x => x.SourceIdentificationCode));
		}

		private void CopyResultCodesToClipboard(IEnumerable<OrderCodeItemViewModel> codes)
		{
			CopyCodesToClipboard(codes.Select(x => x.ResultIdentificationCode));
		}

		private void CopyCodesToClipboard(IEnumerable<string> codes)
		{
			if(codes == null || !codes.Any())
			{
				return;
			}
			var text = string.Join(Environment.NewLine, codes.Where(x => !x.IsNullOrWhiteSpace()));
			_clipboard.SetText(text);
		}

		private void OpenRouteList()
		{
			var selectedItem = ScannedByDriverCodesSelected.FirstOrDefault();
			if(selectedItem == null || selectedItem.SourceDocumentId == null)
			{
				return;
			}
			var entityId = EntityUoWBuilder.ForOpen(selectedItem.SourceDocumentId.Value);
			_navigation.OpenViewModel<RouteListKeepingViewModel, IEntityUoWBuilder>(null, entityId);
		}

		private void OpenCarLoadDocument()
		{
			var selectedItem = ScannedByWarehouseCodesSelected.FirstOrDefault();
			if(selectedItem == null || selectedItem.SourceDocumentId == null)
			{
				return;
			}
			_gtkTabsOpener.OpenCarLoadDocumentDlg(selectedItem.SourceDocumentId.Value);
		}

		private void OpenSelfdeliveryDocument()
		{
			var selectedItem = ScannedBySelfdeliveryCodesSelected.FirstOrDefault();
			if(selectedItem == null || selectedItem.SourceDocumentId == null)
			{
				return;
			}
			_gtkTabsOpener.OpenSelfDeliveryDocumentDlg(selectedItem.SourceDocumentId.Value);
		}

		private void OpenAuthor(IEnumerable<OrderCodeItemViewModel> selected)
		{
			var selectedItem = selected.FirstOrDefault();
			if(selectedItem == null || selectedItem.SourceDocumentId == null)
			{
				return;
			}
			var entityId = EntityUoWBuilder.ForOpen(selectedItem.CodeAuthorId.Value);
			_navigation.OpenViewModel<EmployeeViewModel, IEntityUoWBuilder>(null, entityId);
		}

		private bool OnlyOneSelected(IEnumerable<OrderCodeItemViewModel> selected)
		{
			if(selected == null)
			{
				return false;
			}

			return selected.Count() == 1;
		}
	}
}
