using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using Autofac;
using Core.Infrastructure;
using Microsoft.Extensions.Logging;
using MoreLinq.Extensions;
using QS.Commands;
using QS.Dialog;
using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using QS.Navigation;
using QS.Project.Journal;
using QS.Services;
using QS.Utilities;
using QS.ViewModels;
using QS.ViewModels.Control.EEVM;
using Vodovoz.Core.Application.Sale;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Interfaces;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Core.Domain.Sale.Converters;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Contacts;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Goods.Rent;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Orders;
using Vodovoz.Domain.Sale;
using Vodovoz.Filters.ViewModels;
using Vodovoz.Journals.Nodes.Rent;
using Vodovoz.Presentation.ViewModels.PaymentTypes;
using Vodovoz.Services;
using Vodovoz.Settings.Nomenclature;
using Vodovoz.Settings.Sale;
using Vodovoz.ViewModels.Dialogs.Counterparties;
using Vodovoz.ViewModels.Dialogs.Logistic;
using Vodovoz.ViewModels.Journals.FilterViewModels.Counterparties;
using Vodovoz.ViewModels.Journals.FilterViewModels.Goods;
using Vodovoz.ViewModels.Journals.JournalNodes.Goods;
using Vodovoz.ViewModels.Journals.JournalNodes.Sales;
using Vodovoz.ViewModels.Journals.JournalViewModels.Client;
using Vodovoz.ViewModels.Journals.JournalViewModels.Goods;
using Vodovoz.ViewModels.Journals.JournalViewModels.Logistic;
using Vodovoz.ViewModels.Journals.JournalViewModels.Nomenclatures;
using Vodovoz.ViewModels.Journals.JournalViewModels.Rent;
using Vodovoz.ViewModels.Journals.JournalViewModels.Sale;
using Vodovoz.ViewModels.ViewModels.Logistic;
using Vodovoz.ViewModels.Widgets.Orders;
using VodovozBusiness.Controllers;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;
using VodovozBusiness.EntityRepositories.Sale;
using VodovozBusiness.Factories;
using VodovozBusiness.Nodes;
using VodovozBusiness.Services.Logistics;
using VodovozBusiness.Services.Orders;
using VodovozBusiness.Services.Sale;
using PhoneViewModel = Vodovoz.ViewModels.ViewModels.Counterparty.PhoneViewModel;

namespace Vodovoz.ViewModels.ViewModels.Orders
{
	public class OnlineOrderTemplateViewModel : DialogTabViewModelBase
	{
		private readonly ICommonServices _commonServices;
		private readonly ITemplateItemPriceCalculator _templateItemPriceCalculator;
		private readonly IAddNomenclatureToSaleValidatorFactory _addNomenclatureToSaleValidatorFactory;
		private readonly IOnlineOrderTemplateSettings _templateSettings;
		private readonly IRepeatEveryWeeksConverter _repeatEveryWeeksConverter;
		private readonly ITemplateLogisticsRequirementsHandler _logisticsRequirementsHandler;
		private readonly IOnlineOrderTemplateRepository _templateRepository;
		private readonly ITemplateNextDeliveryDateGenerator _templateDeliveryDateGenerator;
		private readonly IOnlineOrderTemplateDiscrepancyHandler _templateDiscrepancyHandler;
		private readonly IOnlineOrderTemplateStatusHandler _templateStatusHandler;
		private readonly ViewModelEEVMBuilder<DeliveryPoint> _deliveryPointViewModelBuilder;
		private readonly ViewModelEEVMBuilder<DeliverySchedule> _deliveryScheduleViewModelBuilder;
		private readonly ViewModelEEVMBuilder<Phone> _contactPhoneViewModelBuilder;
		private readonly DeliveryPointJournalFilterViewModel _deliveryPointJournalFilterViewModel;
		private readonly Employee _currentEmployee;
		private DateTime? _createdAt;
		private bool _isSelfDelivery;
		private bool _dontArriveBeforeInterval;
		private int? _callBeforeArrivalMinutes;
		private string _comment;
		private int? _bottlesReturn;
		private Phone _contactPhone;
		private decimal? _trifle;
		private OnlineOrderTemplateStatus _status;
		private bool _canSelectPaymentType;
		private OnlineOrderTemplatePaymentType _paymentType;
		private Domain.Client.Counterparty _counterparty;
		private DeliveryPoint _deliveryPoint;
		private DeliverySchedule _deliverySchedule;
		private GeoGroup _selfDeliveryGeoGroup;
		private Employee _author;
		private bool _isInformationTabActivated;
		private bool _isGoodsTabActivated;
		private int _currentPage;
		private WeekDayName? _selectedWeekday;
		private bool _isWeeklySchedule;
		private bool _isMonthlySchedule;
		private TemplateDeliveryScheduleType _deliveryScheduleType;
		private DateTime? _firstDeliveryDate;
		private int? _selectedDayOfMonth;
		private SavedOnlineOrderTemplateData _templateData;
		private OnlineOrderTemplateSaleItem _selectedSaleItem;
		private OnlineOrderTemplatePromoSet _selectedPromoSet;
		private OnlineOrderTemplateFreeRentPackage _selectedFreeRentPackage;
		private IPermissionResult _permissionResult;

		public OnlineOrderTemplateViewModel(
			ILogger<OnlineOrderTemplateViewModel> logger,
			IEntityViewModelContext viewModelContext,
			INavigationManager navigationManager,
			ILifetimeScope lifetimeScope,
			ICommonServices commonServices,
			IEmployeeService employeeService,
			ITemplateItemPriceCalculator templateItemPriceCalculator,
			ITemplateSaleHandler saleHandler,
			IAddNomenclatureToSaleValidatorFactory addNomenclatureToSaleValidatorFactory,
			ISaleDiscountController discountsController,
			INomenclatureSettings nomenclatureSettings,
			IOnlineOrderTemplateSettings templateSettings,
			IRepeatEveryWeeksConverter repeatEveryWeeksConverter,
			ITemplateLogisticsRequirementsHandler logisticsRequirementsHandler,
			IOnlineOrderTemplateRepository templateRepository,
			ITemplateNextDeliveryDateGenerator templateDeliveryDateGenerator,
			IOnlineOrderTemplateDiscrepancyHandler templateDiscrepancyHandler,
			IOnlineOrderTemplateStatusHandler templateStatusHandler,
			ViewModelEEVMBuilder<DeliveryPoint> deliveryPointViewModelBuilder,
			ViewModelEEVMBuilder<DeliverySchedule> deliveryScheduleViewModelBuilder,
			ViewModelEEVMBuilder<Phone> contactPhoneViewModelBuilder,
			DeliveryPointJournalFilterViewModel deliveryPointJournalFilterViewModel,
			SelectPaymentTypeViewModel selectPaymentTypeViewModel
			) : base(viewModelContext.UowFactory, commonServices?.InteractiveService, navigationManager)
		{
			if(nomenclatureSettings == null)
			{
				throw new ArgumentNullException(nameof(nomenclatureSettings));
			}

			_commonServices = commonServices ?? throw new ArgumentNullException(nameof(commonServices));
			_templateItemPriceCalculator = templateItemPriceCalculator ?? throw new ArgumentNullException(nameof(templateItemPriceCalculator));
			SaleHandler = saleHandler ?? throw new ArgumentNullException(nameof(saleHandler));
			_addNomenclatureToSaleValidatorFactory =
				addNomenclatureToSaleValidatorFactory ?? throw new ArgumentNullException(nameof(addNomenclatureToSaleValidatorFactory));
			_templateSettings = templateSettings ?? throw new ArgumentNullException(nameof(templateSettings));
			_repeatEveryWeeksConverter = repeatEveryWeeksConverter ?? throw new ArgumentNullException(nameof(repeatEveryWeeksConverter));
			_logisticsRequirementsHandler = logisticsRequirementsHandler ?? throw new ArgumentNullException(nameof(logisticsRequirementsHandler));
			_templateRepository = templateRepository ?? throw new ArgumentNullException(nameof(templateRepository));
			_templateDeliveryDateGenerator = templateDeliveryDateGenerator ?? throw new ArgumentNullException(nameof(templateDeliveryDateGenerator));
			_templateDiscrepancyHandler = templateDiscrepancyHandler ?? throw new ArgumentNullException(nameof(templateDiscrepancyHandler));
			_templateStatusHandler = templateStatusHandler ?? throw new ArgumentNullException(nameof(templateStatusHandler));
			DiscountsController = discountsController ?? throw new ArgumentNullException(nameof(discountsController));
			_deliveryPointViewModelBuilder = deliveryPointViewModelBuilder ?? throw new ArgumentNullException(nameof(deliveryPointViewModelBuilder));
			_deliveryScheduleViewModelBuilder =
				deliveryScheduleViewModelBuilder ?? throw new ArgumentNullException(nameof(deliveryScheduleViewModelBuilder));
			_contactPhoneViewModelBuilder = contactPhoneViewModelBuilder ?? throw new ArgumentNullException(nameof(contactPhoneViewModelBuilder));
			_deliveryPointJournalFilterViewModel =
				deliveryPointJournalFilterViewModel ?? throw new ArgumentNullException(nameof(deliveryPointJournalFilterViewModel));
			SelectPaymentTypeViewModel = selectPaymentTypeViewModel ?? throw new ArgumentNullException(nameof(selectPaymentTypeViewModel));
			LifetimeScope = lifetimeScope ?? throw new ArgumentNullException(nameof(lifetimeScope));
			_permissionResult = _commonServices.CurrentPermissionService.ValidateEntityPermission(typeof(OnlineOrderTemplate));

			InitializeEntity(viewModelContext);

			_currentEmployee =
				(employeeService ?? throw new ArgumentNullException(nameof(employeeService)))
				.GetEmployeeForUser(UoW, _commonServices.UserService.CurrentUserId);

			if(_currentEmployee is null)
			{
				//Dispose();
				throw new AbortCreatingPageException("Ваш пользователь не привязан к сотруднику. Дальнейшая работа не возможна", "Ошибка");
			}

			Initialize(nomenclatureSettings);
		}

		private void InitializeEntity(IEntityViewModelContext viewModelContext)
		{
			if(viewModelContext is null)
			{
				throw new ArgumentNullException(nameof(viewModelContext));
			}
			
			if(!viewModelContext.EntityId.HasValue)
			{
				Entity = new OnlineOrderTemplate();
			}
			else
			{
				Entity = (OnlineOrderTemplate)UoW.GetById(viewModelContext.EntityType, viewModelContext.EntityId.Value);
				_templateData = Task.Run(() => _templateRepository.GetSavedOnlineOrderTemplateDataAsync(UoW, Entity.Id))
					.Result;
			}
			
			Title = Entity.ToString();
		}

		public ILifetimeScope LifetimeScope { get; }
		public OnlineOrderTemplate Entity { get; set; }
		public ITemplateSaleHandler SaleHandler { get; }
		public ISaleDiscountController DiscountsController { get; }
		
		public bool IsNewEntity => Entity.Id == 0;
		public bool CanEditOnlyFromNew => IsNewEntity && _permissionResult.CanCreate;
		public bool CanEdit => CanEditOnlyFromNew || (!IsNewEntity && _permissionResult.CanUpdate);
		public bool CanPause => Entity.CanPause && CanEdit;
		public bool CanResume => Entity.CanResume && CanEdit;
		public bool CanArchive => OnlineOrderTemplate.CanArchiveStatuses.Contains(Entity.Status) && CanEdit;
		
		public bool HasPermissionsForAlternativePrice { get; private set; }
		
		public IEntityEntryViewModel DeliveryPointEntryViewModel { get; private set; }
		public IEntityEntryViewModel DeliveryScheduleEntryViewModel { get; private set; }
		public IEntityEntryViewModel ContactPhoneEntryViewModel { get; private set; }
		public LogisticsRequirementsViewModel LogisticsRequirementsViewModel { get; private set; }
		public OrderItemDiscountReasonsViewModel SaleItemsDiscountReasonsViewModel { get; private set; }
		public OrderItemDiscountReasonsViewModel PromoSetsDiscountReasonsViewModel { get; private set; }
		public OrderItemDiscountReasonsViewModel FreeRentPackagesDiscountReasonsViewModel { get; private set; }
		public SelectPaymentTypeViewModel SelectPaymentTypeViewModel { get; private set; }

		/// <summary>
		/// Идентификатор номенклатуры быстрой доставки
		/// </summary>
		public int FastDeliveryNomenclatureId { get; private set; }
		
		/// <summary>
		/// Идентификатор номенклатуры платной доставки
		/// </summary>
		public int PaidDeliveryNomenclatureId { get; private set; }

		public int CurrentPage
		{
			get => _currentPage;
			set => SetField(ref _currentPage, value);
		}

		public bool IsInformationTabActivated
		{
			get => _isInformationTabActivated;
			set
			{
				if(SetField(ref _isInformationTabActivated, value) && value)
				{
					CurrentPage = 0;
				}
			}
		}
		
		public bool IsGoodsTabActivated
		{
			get => _isGoodsTabActivated;
			set
			{
				if(SetField(ref _isGoodsTabActivated, value) && value)
				{
					CurrentPage = 1;
				}
			}
		}

		public DateTime? CreatedAt
		{
			get => _createdAt;
			set => SetField(ref _createdAt, value);
		}

		public string CreatedText => CreatedAt.HasValue
			? CreatedAt.Value.ToShortDateString()
			: "создается";
		
		public bool CanShowCreatedField => Entity.Id > 0;

		public GeoGroup SelfDeliveryGeoGroup
		{
			get => _selfDeliveryGeoGroup;
			set => SetField(ref _selfDeliveryGeoGroup, value);
		}
		
		public bool IsSelfDelivery
		{
			get => _isSelfDelivery;
			set => SetField(ref _isSelfDelivery, value);
		}

		public string SourceOnlineOrderIdText => Entity.SourceOnlineOrderId.HasValue
			? Entity.SourceOnlineOrderId.ToString()
			: "Не из онлайн заказа";

		public string LastOnlineOrderIdText => LastOnlineOrderId != null
			? LastOnlineOrderId.ToString()
			: "Еще не выставлялось заказов";
		
		public int? LastOnlineOrderId { get; private set; }

		public TemplateDeliveryScheduleType DeliveryScheduleType
		{
			get => _deliveryScheduleType;
			set
			{
				SetField(ref _deliveryScheduleType, value);
				UpdateScheduleFields();
			}
		}

		public WeekDayName? SelectedWeekday
		{
			get => _selectedWeekday;
			set => SetField(ref _selectedWeekday, value);
		}
		
		public (int RepeatEveryWeeks, string RepeatEveryWeeksText)? SelectedRepeatEveryWeeks { get; set; }
		public IEnumerable<(int RepeatEveryWeeks, string RepeatEveryWeeksText)> RepeatEveryWeeksList { get; private set; }
		
		public DateTime? FirstDeliveryDate
		{
			get => _firstDeliveryDate;
			set => SetField(ref _firstDeliveryDate, value);
		}

		public bool IsWeeklySchedule
		{
			get => _isWeeklySchedule;
			set => SetField(ref _isWeeklySchedule, value);
		}
		
		public int? SelectedDayOfMonth
		{
			get => _selectedDayOfMonth;
			set => SetField(ref _selectedDayOfMonth, value);
		}
		
		public bool IsMonthlySchedule
		{
			get => _isMonthlySchedule;
			set => SetField(ref _isMonthlySchedule, value);
		}
		
		public bool DontArriveBeforeInterval
		{
			get => _dontArriveBeforeInterval;
			set => SetField(ref _dontArriveBeforeInterval, value);
		}
		
		public int? CallBeforeArrivalMinutes
		{
			get => _callBeforeArrivalMinutes;
			set => SetField(ref _callBeforeArrivalMinutes, value);
		}
		
		public string Comment
		{
			get => _comment;
			set => SetField(ref _comment, value);
		}
		
		public virtual int? BottlesReturn
		{
			get => _bottlesReturn;
			set => SetField(ref _bottlesReturn, value);
		}
		
		public Phone ContactPhone
		{
			get => _contactPhone;
			set => SetField(ref _contactPhone, value);
		}
		
		public decimal? Trifle
		{
			get => _trifle;
			set => SetField(ref _trifle, value);
		}

		public OnlineOrderTemplateStatus Status
		{
			get => _status;
			set => SetField(ref _status, value);
		}

		[PropertyChangedAlso(nameof(Status))]
		public string StatusText => Status.GetEnumDisplayName();

		public bool CanSelectPaymentType
		{
			get => _canSelectPaymentType;
			set => SetField(ref _canSelectPaymentType, value);
		}
		
		[PropertyChangedAlso(nameof(PaymentTypeString))]
		public OnlineOrderTemplatePaymentType PaymentType
		{
			get => _paymentType;
			set
			{
				if(SetField(ref _paymentType, value))
				{
					if(value == OnlineOrderTemplatePaymentType.Cash)
					{
						if(!Trifle.HasValue)
						{
							Trifle = 5000m;
						}
					}
					else
					{
						Trifle = 0m;
					}
				}
			}
		}

		public string PaymentTypeString => PaymentType.GetEnumDisplayName();
		
		public IList<OnlineOrderPaymentType> AvailablePaymentTypes { get; private set; }

		public Domain.Client.Counterparty Counterparty
		{
			get => _counterparty;
			set
			{
				if(SetField(ref _counterparty, value))
				{
					ContactPhone = null;
				}
			}
		}

		public DeliveryPoint DeliveryPoint
		{
			get => _deliveryPoint;
			set
			{
				if(SetField(ref _deliveryPoint, value))
				{
					ContactPhone = null;
				}
			}
		}

		public DeliverySchedule DeliverySchedule
		{
			get => _deliverySchedule;
			set => SetField(ref _deliverySchedule, value);
		}
		
		public Employee Author
		{
			get => _author;
			set => SetField(ref _author, value);
		}

		public string AuthorName => Author?.GetPersonNameWithInitials();

		public OnlineOrderTemplateSaleItem SelectedSaleItem
		{
			get => _selectedSaleItem;
			set
			{
				if(SetField(ref _selectedSaleItem, value))
				{
					UpdateItemDiscountReasonsViewModel(value, SaleItemsDiscountReasonsViewModel);
				}
			}
		}

		public OnlineOrderTemplatePromoSet SelectedPromoSet
		{
			get => _selectedPromoSet;
			set
			{
				if(SetField(ref _selectedPromoSet, value))
				{
					UpdateItemDiscountReasonsViewModel(value, PromoSetsDiscountReasonsViewModel);
				}
			}
		}

		public OnlineOrderTemplateFreeRentPackage SelectedFreeRentPackage
		{
			get => _selectedFreeRentPackage;
			set
			{
				if(SetField(ref _selectedFreeRentPackage, value))
				{
					UpdateItemDiscountReasonsViewModel(value, FreeRentPackagesDiscountReasonsViewModel);
				}
			}
		}

		public decimal TemplateSum { get; private set; }
		public string TemplateSumText => CurrencyWorks.GetShortCurrencyString(TemplateSum);
		public decimal TemplateCashSum { get; private set; }
		public string TemplateCashSumText => CurrencyWorks.GetShortCurrencyString(TemplateCashSum);

		public bool CanExpandSaleItems { get; set; }
		public bool CanEditCountSaleItem => CanEditOnlyFromNew;
		public IObservableList<OnlineOrderTemplateSaleItem> SaleItems { get; private set; }
		public bool CanExpandPromoSets { get; set; }
		public bool CanEditCountPromoSet => CanEditOnlyFromNew;
		public IObservableList<OnlineOrderTemplatePromoSet> PromoSets { get; private set; }
		public bool CanExpandFreeRentPackages { get; set; }
		public bool CanEditCountFreeRentPackage => CanEditOnlyFromNew;
		public IObservableList<OnlineOrderTemplateFreeRentPackage> FreeRentPackages { get; private set; }
		public IEnumerable GeoGroups { get; set; }
		public IDictionary<OnlineOrderTemplateStatusChangedType, OnlineOrderTemplateStatusChanged> StatusChangedEvents { get; private set; }

		public ICommand SaveCommand { get; private set; }
		public ICommand CancelCommand { get; private set; }
		
		public ICommand PauseCommand { get; private set; }
		public ICommand ResumeCommand { get; private set; }
		public ICommand ArchiveCommand { get; private set; }
		
		public ICommand SelectPaymentTypeCommand { get; private set; }
		
		
		public ICommand AddForSaleCommand { get; private set; }
		public ICommand AddMasterItemCommand { get; private set; }
		public ICommand RemoveSaleItemCommand { get; private set; }


		public ICommand AddPromoSetCommand { get; private set; }
		public ICommand RemovePromoSetCommand { get; private set; }
		
		public ICommand AddFreeRentPackageCommand { get; private set; }
		public ICommand RemoveFreeRentPackageCommand { get; private set; }

		public void UpdateItemDiscountReasonsViewModel(
			IApplyDiscountReasonItem discountItem,
			OrderItemDiscountReasonsViewModel viewModel
			)
		{
			if(viewModel is null)
			{
				throw new InvalidOperationException("Виджет выбора основания скидки не инициализирован");
			}

			if(discountItem != null)
			{
				viewModel.SetSaleItem(discountItem);
			}
			else
			{
				viewModel.ResetSaleItem();
			}
		}

		public override bool Save(bool needClose)
		{
			var validator = OnlineOrderTemplateEntityValidator.Create();
			var validationResult = validator.Validate(
				new ValidationContext(OnlineOrderTemplateValidationEntity
					.Create(
						Entity.Id,
						Counterparty,
						DeliveryPoint,
						DeliverySchedule,
						ContactPhone,
						PaymentType,
						DeliveryScheduleType,
						CallBeforeArrivalMinutes,
						BottlesReturn,
						SelectedRepeatEveryWeeks?.RepeatEveryWeeks,
						SelectedWeekday,
						FirstDeliveryDate,
						SelectedDayOfMonth,
						Trifle,
						SaleItems,
						PromoSets,
						FreeRentPackages
						)));
			
			if(validationResult != null && validationResult.Any())
			{
				ShowWarningMessage(GetErrors(validationResult));
				return false;
			}

			UpdateEntity();

			//TODO проверка перво даты доставки по общему правилу за два дня
			if(Entity.Id == 0)
			{
				Entity.Status = OnlineOrderTemplateStatus.Active;
			}

			if(UoW.HasChanges)
			{
				// Удаление сохранённого токена
				if(Entity.PaymentByToken != null
					&& Entity.IsArchive)
				{
					//TODO-6121 удалить его из сервиса оплат, чтобы не было списаний
					var payment = UoW.GetById<OnlinePaymentByToken>(Entity.PaymentByToken.Id);
				
					if(payment != null)
					{
						UoW.Delete(payment);
					}
				
					Entity.PaymentByToken = null;
				}
				
				UoW.Save(Entity);

				foreach(var keyPairValue in StatusChangedEvents)
				{
					UoW.Save(keyPairValue.Value);
				}

				foreach(var saleItem in SaleItems)
				{
					UoW.Save(saleItem);
				}
				
				foreach(var promoSet in PromoSets)
				{
					UoW.Save(promoSet);
				}
				
				foreach(var freeRentPackage in FreeRentPackages)
				{
					UoW.Save(freeRentPackage);
				}
				
				UoW.Commit();
			}
			
			Close(false, CloseSource.Save);
			return true;
		}

		private void UpdateEntity()
		{
			Entity.DeliveryPointId = DeliveryPoint.Id;
			Entity.CounterpartyId = Counterparty.Id;
			Entity.PaymentType = PaymentType;
			Entity.CallBeforeArrivalMinutes = CallBeforeArrivalMinutes;
			Entity.DontArriveBeforeInterval = DontArriveBeforeInterval;
			//TODO уточнить по поводу этого пункта. Нужен ли он?
			//Entity.IsNeedConfirmationByCall = ;
			Entity.IsFastDelivery = false;
			Entity.IsSelfDelivery = IsSelfDelivery;
			Entity.SelfDeliveryGeoGroupId = null;
			Entity.ExternalCounterpartyId = null;
			Entity.LogisticsRequirements = null;

			var nextDeliveries = _templateDeliveryDateGenerator.GetTemplateNextDeliveryDates(
				DeliveryScheduleType,
				FirstDeliveryDate,
				SelectedRepeatEveryWeeks?.RepeatEveryWeeks,
				SelectedDayOfMonth);
			
			Entity.Schedule = TemplateDeliveryScheduleData.Create(
				DeliveryScheduleType,
				DeliverySchedule.Id,
				SelectedWeekday,
				SelectedRepeatEveryWeeks?.RepeatEveryWeeks,
				FirstDeliveryDate,
				nextDeliveries[0],
				nextDeliveries[1],
				SelectedDayOfMonth);
			
			Entity.Comment = Comment;
			Entity.Trifle = Trifle;
			Entity.BottlesReturn = BottlesReturn;
		}

		private string GetErrors(IEnumerable<ValidationResult> validationResult)
		{
			var sb = new StringBuilder();
			var i = 1;
			
			foreach(var error in validationResult)
			{
				sb.Append($"{i}. ");
				sb.AppendLine(error.ErrorMessage);
				sb.AppendLine();
				i++;
			}
			
			return sb.ToString();
		}

		private void Initialize(INomenclatureSettings nomenclatureSettings)
		{
			AvailablePaymentTypes = Enum.GetValues(typeof(OnlineOrderPaymentType))
				.Cast<OnlineOrderPaymentType>()
				.ToList();
			
			GeoGroups = UoW.GetAll<GeoGroup>()
				.Where(g => !g.IsArchived)
				.ToList();

			RepeatEveryWeeksList = GenerateRepeatEveryWeeksList();
			
			PaidDeliveryNomenclatureId = nomenclatureSettings.PaidDeliveryNomenclatureId;
			FastDeliveryNomenclatureId = nomenclatureSettings.FastDeliveryNomenclatureId;
			
			InitializeProperties();
			SetPermissions();
			CreateCommands();
			ConfigureEntryViewModels();
			ConfigureSelectPaymentTypeViewModel();
			ConfigureLogisticsRequirementsViewModel();
			ConfigureDiscountReasonsViewModels();
		}

		private void ConfigureDiscountReasonsViewModels()
		{
			SaleItemsDiscountReasonsViewModel = LifetimeScope.Resolve<OrderItemDiscountReasonsViewModel>();
			SaleItemsDiscountReasonsViewModel.Initialize(UoW, DiscountsController);
			PromoSetsDiscountReasonsViewModel = LifetimeScope.Resolve<OrderItemDiscountReasonsViewModel>();
			PromoSetsDiscountReasonsViewModel.Initialize(UoW, DiscountsController);
			FreeRentPackagesDiscountReasonsViewModel = LifetimeScope.Resolve<OrderItemDiscountReasonsViewModel>();
			FreeRentPackagesDiscountReasonsViewModel.Initialize(UoW, DiscountsController);
			UpdateDiscountReasonSensitive();
		}
		
		//TODO-5698 может стоит перенести инициализацию, т.к. мы здесь также получаем шаблон. Получается двойное обращение
		private void InitializeProperties()
		{
			StatusChangedEvents = new Dictionary<OnlineOrderTemplateStatusChangedType, OnlineOrderTemplateStatusChanged>();
			
			if(Entity.Id == 0)
			{
				Author = _currentEmployee;
				SaleItems = new ObservableList<OnlineOrderTemplateSaleItem>();
				PromoSets = new ObservableList<OnlineOrderTemplatePromoSet>();
				FreeRentPackages = new ObservableList<OnlineOrderTemplateFreeRentPackage>();
				CanExpandSaleItems = true;
				CanExpandPromoSets = true;
				CanExpandFreeRentPackages = true;
				PaymentType = OnlineOrderTemplatePaymentType.Cash;
				DeliveryScheduleType = TemplateDeliveryScheduleType.Weekly;
			}
			else if(_templateData != null)
			{
				InitializeBySavedEntity();
				CheckTemplate();
			}
			else
			{
				throw new InvalidOperationException("Что-то пошло не так, возможно передан не существующий идентификатор шаблона!");
			}
		}

		private void CheckTemplate()
		{
			_templateDiscrepancyHandler.Analyze(
				UoW,
				Entity.Source,
				SaleItems,
				PromoSets,
				FreeRentPackages,
				DeliveryPoint,
				Counterparty,
				false
			);
		}

		private void InitializeBySavedEntity()
		{
			if(_templateData.Template is null)
			{
				throw new InvalidOperationException("Что-то пошло не так, возможно передан не существующий идентификатор шаблона!");
			}
			
			SaleItems = new ObservableList<OnlineOrderTemplateSaleItem>(_templateData.SaleItems);
			PromoSets = new ObservableList<OnlineOrderTemplatePromoSet>(_templateData.PromoSets);
			FreeRentPackages = new ObservableList<OnlineOrderTemplateFreeRentPackage>(_templateData.FreeRentPackages);
			UpdateSum();

			Counterparty = _templateData.Counterparty;
			DeliveryPoint = _templateData.DeliveryPoint;
			PaymentType = Entity.PaymentType;
			Author = _templateData.Author;
			CreatedAt = Entity.CreatedAt;
			Status = Entity.Status;
			LastOnlineOrderId = Entity.LastOnlineOrderId;

			DeliveryScheduleType = Entity.Schedule.ScheduleType;
			SelectedRepeatEveryWeeks = Entity.Schedule.RepeatEveryWeeks != null
				? RepeatEveryWeeksList.FirstOrDefault(x => x.RepeatEveryWeeks == Entity.Schedule.RepeatEveryWeeks)
				: ((int RepeatEveryWeeks, string RepeatEveryWeeksText)?)null;
			SelectedWeekday = Entity.Schedule.Weekday;
			FirstDeliveryDate = Entity.Schedule.FirstDeliveryDate;

			SelectedDayOfMonth = Entity.Schedule.DayOfMonth ?? 0;
			DeliverySchedule = _templateData.DeliverySchedule;
			
			CallBeforeArrivalMinutes = Entity.CallBeforeArrivalMinutes;
			DontArriveBeforeInterval = Entity.DontArriveBeforeInterval;
			
			Comment = Entity.Comment;
			
			BottlesReturn = Entity.BottlesReturn;
			Trifle = Entity.Trifle;

			CanExpandSaleItems = SaleItems.Any();
			CanExpandPromoSets = PromoSets.Any();
			CanExpandFreeRentPackages = FreeRentPackages.Any();
		}

		private IEnumerable<(int RepeatEveryWeeks, string RepeatEveryWeeksText)> GenerateRepeatEveryWeeksList()
		{
			var repeatEveryWeeksList = new List<(int RepeatEveryWeeks, string RepeatEveryWeeksText)>();
			
			//теоретически, нижнюю границу могут поменять со временем, поэтому хардкодим на единице для уже созданных
			var min = Entity.Id > 0
				? 1
				: _templateSettings.RepeatEveryWeeksMin;
			
			var max = _templateSettings.RepeatEveryWeeksMax;

			for(var i = min; i <= max; i++)
			{
				repeatEveryWeeksList.Add((i, _repeatEveryWeeksConverter.Convert(i)));
			}
			
			return repeatEveryWeeksList;
		}

		private void SetPermissions()
		{
			HasPermissionsForAlternativePrice = false;
		}
		
		private void CreateCommands()
		{
			SaveCommand = new DelegateCommand(() => Save(false));
			CancelCommand = new DelegateCommand(() => Close(false, CloseSource.Cancel));
			PauseCommand = new DelegateCommand(Pause);
			ResumeCommand = new DelegateCommand(Resume);
			ArchiveCommand = new DelegateCommand(Archive);
			AddForSaleCommand = new DelegateCommand(AddForSale, () => CanEditOnlyFromNew);
			AddMasterItemCommand = new DelegateCommand(AddMasterItem, () => CanEditOnlyFromNew);
			RemoveSaleItemCommand = new DelegateCommand<IEnumerable<ISaleItem>>(
				RemoveSaleItem, saleItems => CanEditOnlyFromNew);
			SelectPaymentTypeCommand = new DelegateCommand(SelectPaymentType);
			AddPromoSetCommand = new DelegateCommand(AddPromoSet, () => CanEditOnlyFromNew);
			RemovePromoSetCommand = new DelegateCommand<IEnumerable<OnlineOrderTemplatePromoSet>>(
				RemovePromoSet, promoSets => CanEditOnlyFromNew);
			AddFreeRentPackageCommand = new DelegateCommand(AddFreeRentPackage, () => CanEditOnlyFromNew);
			RemoveFreeRentPackageCommand = new DelegateCommand<IEnumerable<OnlineOrderTemplateFreeRentPackage>>(
				RemoveFreeRentPackage, rentPackages => CanEditOnlyFromNew);
		}

		private void Archive()
		{
			if(!CanArchive)
			{
				_commonServices.InteractiveService.ShowMessage(
					ImportanceLevel.Warning,
					"Нельзя архивировать шаблон автозаказа в этом состоянии"
				);
				
				return;
			}

			NavigationManager.OpenViewModel<OnlineOrdersTemplatesArchivingReasonsJournalViewModel>(
				this,
				OpenPageOptions.AsSlave,
				conf => conf.OnSelectResult += OnArchivingReasonSelectResult
				);
		}

		private void Resume()
		{
			if(!CanResume)
			{
				_commonServices.InteractiveService.ShowMessage(
					ImportanceLevel.Warning,
					"Нельзя возобновить шаблон автозаказа в этом состоянии"
				);
				
				return;
			}
			
			var page = NavigationManager
				.OpenViewModel<ChooseOnlineOrderTemplateResumeDatesWindowViewModel, IUnitOfWork, OnlineOrderTemplate>(
					this, UoW, Entity, OpenPageOptions.AsSlave);

			page.PageClosed += OnChooseResumeDatesClosed;
		}

		private void OnChooseResumeDatesClosed(object sender, PageClosedEventArgs e)
		{
			if(!(sender is IPage<ChooseOnlineOrderTemplateResumeDatesWindowViewModel> page))
			{
				return;
			}
			
			page.PageClosed -= OnChooseResumeDatesClosed;

			if(page.ViewModel.SelectedResumeDate != null)
			{
				var resumeResult = _templateStatusHandler
					.ResumeTemplate(
						UoW,
						Entity,
						page.ViewModel.SelectedResumeDate.Value.DeliveryDate,
						null,
						_currentEmployee.Id
						);

				if(resumeResult.IsFailure)
				{
					ShowWarningMessage(resumeResult.GetErrorsString(), "Не удалось возобновить шаблон автозаказа");
				}
			
				//т.к. мы ничего заранее не сохраняем в сессии, то если вдруг выполняли какие-либо действия с шаблоном
				//просто очищаем его

				if(resumeResult.Value != null)
				{
					StatusChangedEvents.Clear();
					StatusChangedEvents.Add(OnlineOrderTemplateStatusChangedType.ToResume, resumeResult.Value);
				}
			}
		}

		private void Pause()
		{
			if(!CanPause)
			{
				_commonServices.InteractiveService.ShowMessage(
					ImportanceLevel.Warning,
					"Нельзя остановить шаблон автозаказа в этом состоянии"
					);
				
				return;
			}

			var pauseResult = _templateStatusHandler.PauseTemplate(UoW, Entity, null, _currentEmployee.Id);

			if(pauseResult.IsFailure)
			{
				ShowWarningMessage(pauseResult.GetErrorsString(), "Не удалось остановить шаблон автозаказа");
			}
			
			//т.к. мы ничего заранее не сохраняем в сессии, то если вдруг выполняли какие-либо действия с шаблоном
			//просто очищаем его
			if(pauseResult.Value != null)
			{
				StatusChangedEvents.Clear();
				StatusChangedEvents.Add(OnlineOrderTemplateStatusChangedType.ToPause, pauseResult.Value);
			}
		}

		private void RemovePromoSet(IEnumerable<OnlineOrderTemplatePromoSet> templatePromoSets)
		{
			SaleHandler.TryRemovePromoSets(UoW, GetSaleSource(), templatePromoSets);
			UpdateSum();
		}
		
		private void AddFreeRentPackage()
		{
			if(!IsValidEntityForItemAdding())
			{
				return;
			}
			
			NavigationManager.OpenViewModel<FreeRentPackagesJournalViewModel, Action<FreeRentPackagesFilterViewModel>>(
				this,
				f =>
				{
					f.RestrictArchieved = false;
					f.OnlySentToExternalSource = true;
					f.CanChangeOnlySentToExternalSource = false;
				},
				OpenPageOptions.AsSlave,
				conf =>
				{
					conf.SelectionMode = JournalSelectionMode.Multiple;
					conf.OnSelectResult += OnFreeRentPackageSelect;
				});
		}

		private void OnFreeRentPackageSelect(object sender, JournalSelectedEventArgs e)
		{
			(sender as FreeRentPackagesJournalViewModel).OnSelectResult -= OnFreeRentPackageSelect;
			var selectedNodes = e.GetSelectedObjects<FreeRentPackagesJournalNode>();

			if(!selectedNodes.Any())
			{
				return;
			}
			
			var saleSource = GetSaleSource();

			if(selectedNodes.Length == 1)
			{
				var newPackage = SaleHandler.TryAddFreeRentPackage(saleSource, UoW.GetById<FreeRentPackage>(selectedNodes[0].Id));
				UpdateDiscrepancy(newPackage);
			}
			else
			{
				var rentPackageIds = selectedNodes
					.Select(x => x.Id)
					.ToList();
				
				var rentPackages = UoW.GetAll<FreeRentPackage>()
					.Where(x => rentPackageIds.Contains(x.Id))
					.ToList();
				
				var packages = SaleHandler.TryAddFreeRentPackages(saleSource, rentPackages);
				packages.ForEach(UpdateDiscrepancy);
			}
			UpdateSum();
		}

		private void RemoveFreeRentPackage(IEnumerable<OnlineOrderTemplateFreeRentPackage> rentPackages)
		{
			SaleHandler.TryRemoveFreeRentPackages(GetSaleSource(), rentPackages);
			UpdateSum();
		}

		private void ConfigureEntryViewModels()
		{
			if(Counterparty != null)
			{
				_deliveryPointJournalFilterViewModel.Counterparty = Counterparty;
			}

			var deliveryPointViewModel =  _deliveryPointViewModelBuilder
				.SetUnitOfWork(UoW)
				.SetViewModel(this)
				.ForProperty(this, x => x.DeliveryPoint)
				.UseViewModelJournalAndAutocompleter<DeliveryPointByClientJournalViewModel, DeliveryPointJournalFilterViewModel>(
					_deliveryPointJournalFilterViewModel)
				.UseViewModelDialog<DeliveryPointViewModel>()
				.Finish();

			deliveryPointViewModel.CanViewEntity = false;
			deliveryPointViewModel.IsEditable = CanEditOnlyFromNew;
			DeliveryPointEntryViewModel = deliveryPointViewModel;

			var deliveryScheduleViewModel =  _deliveryScheduleViewModelBuilder
				.SetUnitOfWork(UoW)
				.SetViewModel(this)
				.ForProperty(this, x => x.DeliverySchedule)
				.UseViewModelJournalAndAutocompleter<DeliveryScheduleJournalViewModel>()
				.UseViewModelDialog<DeliveryScheduleViewModel>()
				.Finish();

			deliveryScheduleViewModel.CanViewEntity = false;
			deliveryScheduleViewModel.IsEditable = CanEdit;
			DeliveryScheduleEntryViewModel = deliveryScheduleViewModel;
			
			var contactPhoneEntryViewModel =  _contactPhoneViewModelBuilder
				.SetUnitOfWork(UoW)
				.SetViewModel(this)
				.ForProperty(this, x => x.ContactPhone)
				.UseViewModelJournalAndAutocompleter<PhonesJournalViewModel, PhonesJournalFilterViewModel>(f =>
					{
						f.Counterparty = Counterparty;
						f.DeliveryPoint = DeliveryPoint;
					})
				.UseViewModelDialog<PhoneViewModel>()
				.Finish();

			deliveryScheduleViewModel.CanViewEntity = false;
			deliveryScheduleViewModel.IsEditable = CanEdit;
			ContactPhoneEntryViewModel = contactPhoneEntryViewModel;
		}
		
		private void ConfigureSelectPaymentTypeViewModel()
		{
			SelectPaymentTypeViewModel.SetEnumPaymentType(typeof(OnlineOrderTemplatePaymentType));
			SelectPaymentTypeViewModel.PaymentTypeSelected += OnPaymentTypeSelected;
		}

		private void OnPaymentTypeSelected(object sender, SelectPaymentTypeViewModel.PaymentTypeSelectedEventArgs e)
		{
			PaymentType = (OnlineOrderTemplatePaymentType)e.PaymentType;
		}

		//TODO-5696 добавить сохранение логистических требований при создании шаблона
		private void ConfigureLogisticsRequirementsViewModel()
		{
			LogisticsRequirementsViewModel = new LogisticsRequirementsViewModel(
				Entity.LogisticsRequirements
				?? _logisticsRequirementsHandler.GetLogisticsRequirements(
					LogisticsRequirementsSource.Create(Counterparty, DeliveryPoint, Entity.LogisticsRequirements, Entity.IsSelfDelivery)),
				_commonServices);
		}
		
		private void UpdateScheduleFields()
		{
			if(_deliveryScheduleType == TemplateDeliveryScheduleType.Weekly)
			{
				IsMonthlySchedule = false;
				IsWeeklySchedule = true;
				SelectedDayOfMonth = null;
			}
			else
			{
				IsMonthlySchedule = true;
				IsWeeklySchedule = false;
				SelectedWeekday = null;
			}
		}

		private void AddForSale()
		{
			if(!IsValidEntityForItemAdding())
			{
				return;
			}

			var canAddNomenclatureResult = _addNomenclatureToSaleValidatorFactory
				.Create()
				.CanAddNomenclature(GetSaleSource());
			
			if(canAddNomenclatureResult.IsFailure)
			{
				_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Warning, canAddNomenclatureResult.GetErrorsString());
				return;
			}
			
			var defaultCategory = NomenclatureCategory.water;
			//уточнить по поводу этой настройки
			/*if(CurrentUserSettings.Settings.DefaultSaleCategory.HasValue)
			{
				defaultCategory = CurrentUserSettings.Settings.DefaultSaleCategory.Value;
			}*/

			NavigationManager.OpenViewModel<NomenclaturesJournalViewModel, Action<NomenclatureFilterViewModel>>(
				this,
				f =>
				{
					f.AvailableCategories = NomenclatureEntity.GetCategoriesForSaleToOrder();
					f.SelectCategory = defaultCategory;
					f.SelectSaleCategory = SaleCategory.forSale;
					f.RestrictArchive = false;
					f.CanChangeShowArchive = false;
					f.CanChangeOnlyOnlineNomenclatures = false;
					f.OnlyOnlineNomenclatures = true;
				},
				OpenPageOptions.AsSlaveIgnoreHash,
				vm =>
				{
					vm.SelectionMode = JournalSelectionMode.Multiple;
					vm.AdditionalJournalRestriction = new NomenclaturesForOrderJournalRestriction(_commonServices);
					vm.TabName = "Номенклатура на продажу";
					vm.CalculateQuantityOnStock = true;
					vm.OnSelectResult += OnSelectSaleItemsNomenclatures;
				});
		}

		private void OnSelectSaleItemsNomenclatures(object sender, JournalSelectedEventArgs args)
		{
			(sender as JournalViewModelBase).OnSelectResult -= OnSelectSaleItemsNomenclatures;
			
			var selectedNodes = args.GetSelectedObjects<NomenclatureJournalNode>();

			if(!selectedNodes.Any())
			{
				return;
			}
			
			var sb = new StringBuilder();
			var addedItems = new List<ISaleItem>();

			foreach(var node in selectedNodes)
			{
				var addingResult = SaleHandler.TryAddNomenclature(
					UoW,
					GetSaleSource(),
					UoW.Session.Get<Nomenclature>(node.Id)
					);

				if(addingResult.IsFailure)
				{
					sb.AppendLine(addingResult.GetErrorsString());
				}
				else
				{
					addedItems.AddRange(addingResult.Value);
				}
			}

			if(sb.Length > 0)
			{
				ShowWarningMessage(sb.ToString(), "Нет возможности добавить все выбранные позиции");
			}

			if(addedItems.Any())
			{
				addedItems.ForEach(UpdateDiscrepancy);
				UpdateSum();
			}
		}
		
		private void AddMasterItem()
		{
			if(!IsValidEntityForItemAdding())
			{
				return;
			}
			
			NavigationManager.OpenViewModel<NomenclaturesJournalViewModel, Action<NomenclatureFilterViewModel>>(
				this,
				f =>
				{
					f.AvailableCategories = new[] { NomenclatureCategory.master };
					f.RestrictCategory = NomenclatureCategory.master;
					f.RestrictArchive = false;
					f.CanChangeOnlyOnlineNomenclatures = false;
					f.OnlyOnlineNomenclatures = true;
				},
				OpenPageOptions.AsSlave,
				vm =>
				{
					vm.SelectionMode = JournalSelectionMode.Single;
					vm.AdditionalJournalRestriction = new NomenclaturesForOrderJournalRestriction(_commonServices);
					vm.TabName = "Сервисное обслуживание";
					vm.CalculateQuantityOnStock = true;
					vm.OnSelectResult += OnSelectServiceNomenclatures;
				});
		}

		private void OnSelectServiceNomenclatures(object sender, JournalSelectedEventArgs e)
		{
			(sender as JournalViewModelBase).OnSelectResult -= OnSelectServiceNomenclatures;
			var selectedNode = e.SelectedObjects
				.Cast<NomenclatureJournalNode>()
				.FirstOrDefault();

			if(selectedNode == null)
			{
				return;
			}

			var newItemsResult = SaleHandler.TryAddNomenclature(
				UoW,
				GetSaleSource(),
				UoW.Session.Get<Nomenclature>(selectedNode.Id)
				);

			if(newItemsResult.IsFailure)
			{
				ShowWarningMessage(newItemsResult.GetErrorsString(), "Нет возможности добавить все выбранные позиции");
			}
			else
			{
				newItemsResult.Value.ForEach(UpdateDiscrepancy);
				UpdateDeliveryCost();
				UpdateSum();
			}
		}
		
		private void AddPromoSet()
		{
			if(!IsValidEntityForItemAdding())
			{
				return;
			}
			
			NavigationManager.OpenViewModel<PromotionalSetsJournalViewModel, Action<PromotionalSetsJournalFilterViewModel>>(
				this,
				f =>
				{
					f.ShowArchive = false;
					f.CanChangeShowArchive = false;
					f.OnlySentToExternalSource = true;
					f.CanChangeOnlySentToExternalSource = false;
				},
				OpenPageOptions.AsSlave,
				conf =>
				{
					conf.SelectionMode = JournalSelectionMode.Single;
					conf.OnSelectResult += OnPromoSetSelect;
				});
		}

		private void OnPromoSetSelect(object sender, JournalSelectedEventArgs e)
		{
			(sender as PromotionalSetsJournalViewModel).OnSelectResult -= OnPromoSetSelect;
			var selectedNodes = e.GetSelectedObjects<PromotionalSetJournalNode>();

			if(!selectedNodes.Any())
			{
				return;
			}

			foreach(var selectedNode in selectedNodes)
			{
				var promoSet = UoW.GetById<PromotionalSet>(selectedNode.Id);
				var addPromoResult = SaleHandler.TryAddPromoSet(UoW, GetSaleSource(), _commonServices.InteractiveService, promoSet);

				if(addPromoResult.IsFailure)
				{
					_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Warning, addPromoResult.GetErrorsString());
				}
				else
				{
					UpdateDiscrepancy(addPromoResult.Value);
					UpdateSum();
				}
			}
		}
		
		private void RemoveSaleItem(IEnumerable<ISaleItem> selectedItems)
		{
			foreach(var saleItem in selectedItems)
			{
				SaleHandler.TryRemoveSaleItem(UoW, GetSaleSource(), saleItem);
			}
			
			UpdateDeliveryCost();
			UpdateSum();
		}

		private void SelectPaymentType()
		{
			
		}

		public void SetPrice(
			ISaleItem saleItem,
			decimal newPrice
			)
		{
			SaleHandler.SetPrice(GetSaleSource(), saleItem, (SaleItemPriceType.User, newPrice));
			UpdateDiscrepancy(saleItem);
			UpdateSum();
		}

		public void UpdateDeliveryCost()
		{
			SaleHandler.UpdateDeliveryCost(UoW, GetSaleSource());
			UpdateSum();
		}

		public void SetCount(
			ISaleItem saleItem,
			decimal newCount
			)
		{
			SaleHandler.SetCount(GetSaleSource(), saleItem, newCount);
			UpdateDiscrepancy(saleItem);
			UpdateSum();
		}

		public void SetCustomDiscount(
			IApplyDiscountReasonItem discountItem,
			IDiscountValue discountValue
		)
		{
			DiscountsController.SetCustomDiscount(UoW, discountItem, discountValue);
			UpdateDiscrepancy(discountItem);
			UpdateSum();
		}

		private OnlineOrderTemplateSaleSource GetSaleSource() =>
			OnlineOrderTemplateSaleSource.Create(
				Entity,
				_templateDeliveryDateGenerator.GetNextDeliveryDate(
					DeliveryScheduleType,
					FirstDeliveryDate,
					SelectedRepeatEveryWeeks?.RepeatEveryWeeks,
					SelectedDayOfMonth),
				Author,
				Counterparty,
				DeliveryPoint,
				SaleItems,
				PromoSets,
				FreeRentPackages,
				false);
		
		private void UpdateDiscountReasonSensitive()
		{
			var sensitive = CanEdit;

			if(SaleItemsDiscountReasonsViewModel != null)
			{
				SaleItemsDiscountReasonsViewModel.IsEditEnabled = sensitive;
			}
			
			if(PromoSetsDiscountReasonsViewModel != null)
			{
				PromoSetsDiscountReasonsViewModel.IsEditEnabled = sensitive;
			}
			
			if(FreeRentPackagesDiscountReasonsViewModel != null)
			{
				FreeRentPackagesDiscountReasonsViewModel.IsEditEnabled = false;
			}
		}
		
		private void UpdateDiscrepancy(object saleItem)
		{
			if(saleItem is null)
			{
				return;
			}
			
			if(saleItem is OnlineOrderTemplateSaleItem templateSaleItem)
			{
				_templateDiscrepancyHandler.AnalyzeSaleItem(
					UoW,
					Entity.Source,
					SaleItems,
					templateSaleItem,
					DeliveryPoint,
					Counterparty,
					false
				);
			}
			else if(saleItem is OnlineOrderTemplatePromoSet templatePromoSet)
			{
				_templateDiscrepancyHandler.AnalyzePromoSet(
					UoW,
					Entity.Source,
					templatePromoSet
				);
			}
			else if(saleItem is OnlineOrderTemplateFreeRentPackage templateRentPackage)
			{
				_templateDiscrepancyHandler.AnalyzeFreeRentPackage(
					UoW,
					Entity.Source,
					templateRentPackage
				);
			}
			else
			{
				throw new InvalidOperationException(
					$"Для позиции {saleItem.GetType()} не реализован пересчет расхождений! Проверь ${nameof(UpdateDiscrepancy)}");
			}
		}
		
		private void UpdateSum()
		{
			TemplateSum = 0m;
			TemplateCashSum = 0m;
			
			foreach(var saleItem in SaleItems)
			{
				CalculateSum(saleItem);
			}
			
			foreach(var promoSet in PromoSets)
			{
				CalculateSum(promoSet);
			}
			
			foreach(var rentPackage in FreeRentPackages)
			{
				CalculateSum(rentPackage);
			}
			
			OnPropertyChanged(nameof(TemplateSumText));
			OnPropertyChanged(nameof(TemplateCashSumText));
		}
		
		private void CalculateSum(OnlineOrderTemplateItemBase item)
		{
			TemplateSum += item.Sum;

			if(PaymentType == OnlineOrderTemplatePaymentType.Cash)
			{
				TemplateCashSum += item.Sum;
			}
		}
		
		private void OnArchivingReasonSelectResult(object sender, JournalSelectedEventArgs e)
		{
			(sender as JournalViewModelBase).OnSelectResult -= OnArchivingReasonSelectResult;
			
			var firstSelectedNode = e
				.GetSelectedObjects<OnlineOrdersTemplatesArchivingReasonsJournalNode>()
				.FirstOrDefault();

			if(firstSelectedNode is null)
			{
				return;
			}
			
			var archiveResult = _templateStatusHandler.ArchiveTemplate(UoW, Entity, null, _currentEmployee.Id, firstSelectedNode.Id);

			if(archiveResult.IsFailure)
			{
				ShowWarningMessage(archiveResult.GetErrorsString(), "Не удалось заархивировать шаблон автозаказа");
			}
			
			//т.к. мы ничего заранее не сохраняем в сессии, то если вдруг выполняли какие-либо действия с шаблоном
			//просто очищаем его

			if(archiveResult.Value != null)
			{
				StatusChangedEvents.Clear();
				StatusChangedEvents.Add(OnlineOrderTemplateStatusChangedType.ToArchive, archiveResult.Value);
			}
		}
		
		private bool IsValidEntityForItemAdding()
		{
			var validator = OnlineOrderTemplateEntityValidator.Create();
			var validationResult = validator.ValidateForItemAdding(
				new ValidationContext(OnlineOrderTemplateValidationEntity
					.Create(
						Entity.Id,
						Counterparty,
						DeliveryPoint,
						DeliverySchedule,
						ContactPhone,
						PaymentType,
						DeliveryScheduleType,
						CallBeforeArrivalMinutes,
						BottlesReturn,
						SelectedRepeatEveryWeeks?.RepeatEveryWeeks,
						SelectedWeekday,
						FirstDeliveryDate,
						SelectedDayOfMonth,
						Trifle,
						SaleItems,
						PromoSets,
						FreeRentPackages
					)));
			
			if(validationResult != null && validationResult.Any())
			{
				ShowWarningMessage(GetErrors(validationResult));
				return false;
			}

			return true;
		}
	}
}
