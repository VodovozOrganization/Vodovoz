using Autofac;
using Mindbox.Library;
using Mindbox.Library.Services;
using Core.Infrastructure;
using Edo.Common.Services;
using Edo.Transport;
using EdoService.Library;
using Gamma.ColumnConfig;
using Gamma.GtkWidgets;
using Gamma.Utilities;
using Gamma.Widgets;
using GLib;
using Gtk;
using NHibernate;
using NHibernate.Transform;
using NLog;
using QS.Banks.Domain;
using QS.Banks.Repositories;
using QS.Dialog;
using QS.Dialog.Gtk;
using QS.Dialog.GtkUI;
using QS.Dialog.GtkUI.FileDialog;
using QS.DomainModel.Entity;
using QS.DomainModel.UoW;
using QS.Extensions.Observable.Collections.List;
using QS.Navigation;
using QS.Project.Domain;
using QS.Project.Journal;
using QS.Project.Journal.DataLoader;
using QS.Project.Journal.EntitySelector;
using QS.Project.Services;
using QS.Services;
using QS.Tdi;
using QS.Utilities;
using QS.Utilities.Text;
using QS.ViewModels.Control.EEVM;
using QS.ViewModels.Extension;
using QSOrmProject;
using QSProjectsLib;
using QSWidgetLib;
using RevenueService.Client;
using RevenueService.Client.Dto;
using RevenueService.Client.Extensions;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Data.Bindings.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using TrueMarkApi.Client;
using Vodovoz.Core.Application.Errors;
using Vodovoz.Core.Application.FileStorage;
using Vodovoz.Core.Data.Repositories;
using Vodovoz.Core.Domain.Clients;
using Vodovoz.Core.Domain.TrueMark;
using Vodovoz.Core.Domain.Edo;
using Vodovoz.Core.Domain.Employees;
using Vodovoz.Core.Domain.Orders;
using Vodovoz.Core.Domain.Permissions;
using Vodovoz.Core.Domain.StoredEmails;
using Vodovoz.Domain;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Client.ClientClassification;
using Vodovoz.Domain.Contacts;
using Vodovoz.Domain.Employees;
using Vodovoz.Domain.Goods;
using Vodovoz.Domain.Logistic;
using Vodovoz.Domain.Organizations;
using Vodovoz.Domain.Retail;
using Vodovoz.EntityRepositories;
using Vodovoz.EntityRepositories.Counterparties;
using Vodovoz.Factories;
using Vodovoz.Filters.ViewModels;
using Vodovoz.FilterViewModels;
using Vodovoz.JournalViewModels;
using Vodovoz.Models;
using Vodovoz.Presentation.ViewModels.AttachedFiles;
using Vodovoz.Services;
using Vodovoz.Settings.Common;
using Vodovoz.Settings.Contacts;
using Vodovoz.Settings.Counterparty;
using Vodovoz.Settings.Edo;
using Vodovoz.Settings;
using Vodovoz.Core.Domain.Rules.Edo;
using Vodovoz.Settings.Organizations;
using Vodovoz.Settings.Roboats;
using Vodovoz.SidePanel;
using Vodovoz.SidePanel.InfoProviders;
using Vodovoz.TempAdapters;
using Vodovoz.Tools;
using Vodovoz.ViewModel;
using Vodovoz.ViewModels.Client;
using Vodovoz.ViewModels.Counterparties;
using Vodovoz.ViewModels.Dialogs.Complaints;
using Vodovoz.ViewModels.Edo;
using Vodovoz.ViewModels.Journals.FilterViewModels.Employees;
using Vodovoz.ViewModels.Journals.JournalFactories;
using Vodovoz.ViewModels.Journals.JournalNodes.Client;
using Vodovoz.ViewModels.Journals.JournalNodes.Goods;
using Vodovoz.ViewModels.Journals.JournalViewModels.Goods;
using Vodovoz.ViewModels.TempAdapters;
using Vodovoz.ViewModels.ViewModels.Contacts;
using Vodovoz.ViewModels.ViewModels.Counterparty;
using Vodovoz.ViewModels.ViewModels.Goods;
using Vodovoz.ViewModels.ViewModels.Logistic;
using Vodovoz.Views.Client;
using VodovozBusiness.Controllers;
using VodovozBusiness.EntityRepositories.Edo;
using VodovozBusiness.Nodes;
using IOrganizationRepository = Vodovoz.EntityRepositories.Organizations.IOrganizationRepository;
using IOrderRepository = Vodovoz.EntityRepositories.Orders.IOrderRepository;
using Selection = Gdk.Selection;

namespace Vodovoz
{
	public partial class CounterpartyDlg : EntityDialogBase<Counterparty>, ICounterpartyInfoProvider, ITDICloseControlTab,
		IAskSaveOnCloseViewModel, INotifyPropertyChanged
	{
		private ILifetimeScope _lifetimeScope = Startup.AppDIContainer.BeginLifetimeScope();
		private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

		private readonly bool _canSetWorksThroughOrganization =
			ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission("can_set_organization_from_order_and_counterparty");
		private readonly bool _canEditClientRefer =
			ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission(CounterpartyPermissions.CanEditClientRefer);
		private readonly int _currentUserId = ServicesConfig.UserService.CurrentUserId;
		private readonly IEmployeeService _employeeService = ScopeProvider.Scope.Resolve<IEmployeeService>();
		private readonly IValidationContextFactory _validationContextFactory = new ValidationContextFactory();
		private readonly ICounterpartyRepository _counterpartyRepository = ScopeProvider.Scope.Resolve<ICounterpartyRepository>();
		private readonly IPhoneRepository _phoneRepository = ScopeProvider.Scope.Resolve<IPhoneRepository>();
		private readonly IEmailRepository _emailRepository = ScopeProvider.Scope.Resolve<IEmailRepository>();
		private readonly IOrganizationRepository _organizationRepository = ScopeProvider.Scope.Resolve<IOrganizationRepository>();
		private readonly IExternalCounterpartyRepository _externalCounterpartyRepository = ScopeProvider.Scope.Resolve<IExternalCounterpartyRepository>();
		private readonly IEdoDocflowRepository _edoDocflowRepository = ScopeProvider.Scope.Resolve<IEdoDocflowRepository>();
		private readonly IContactSettings _contactsSettings = ScopeProvider.Scope.Resolve<IContactSettings>();
		private readonly ICommonServices _commonServices = ServicesConfig.CommonServices;
		private readonly IInteractiveService _interactiveService = ServicesConfig.InteractiveService;
		private readonly IEmailTypeSettings _emailTypeSettings = ScopeProvider.Scope.Resolve<IEmailTypeSettings>();
		private readonly IClientsTrueMarkRegistrationCheckService _clientsTrueMarkRegistration = ScopeProvider.Scope.Resolve<IClientsTrueMarkRegistrationCheckService>();
		private EdoInOrderDocumentActionsViewModel _edoInOrderDocumentActionsViewModel;
		private IEdoRequestCreatedEventPublisher _edoRequestCreatedEventPublisher;
		private RoboatsJournalsFactory _roboatsJournalsFactory;
		private IEdoOperatorsJournalFactory _edoOperatorsJournalFactory;
		private IEmailSettings _emailSettings;
		private ICounterpartyJournalFactory _counterpartySelectorFactory;
		private ValidationContext _validationContext;
		private Employee _currentEmployee;
		private PhonesViewModel _phonesViewModel;
		private double _emailLastScrollPosition;
		private CounterpartyEdoAccountsViewModel _counterpartyEdoAccountsViewModel;
		private ICounterpartyEdoAccountController _counterpartyEdoAccountController;
		private ITrueMarkApiClient _trueMarkApiClient;
		private CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
		private CancellationTokenSource _cancellationTokenCheckLiquidationSource = new CancellationTokenSource();
		private IEdoSettings _edoSettings;
		private ICounterpartySettings _counterpartySettings;
		private IOrganizationSettings _organizationSettings = ScopeProvider.Scope.Resolve<IOrganizationSettings>();
		private IRevenueServiceClient _revenueServiceClient;
		private ICounterpartyService _counterpartyService;
		private IDeleteEntityService _deleteEntityService;
		private ICurrentPermissionService _currentPermissionService;
		private IEdoService _edoService;
		private IUnitOfWorkFactory _unitOfWorkFactory;
		private IAttachedFileInformationsViewModelFactory _attachmentsViewModelFactory;
		private ICounterpartyFileStorageService _counterpartyFileStorageService;
		private IGeneralSettings _generalSettings;
		private IOrderRepository _orderRepository;
		private const int _edoDocumentsPageSize = 100;
		private IObservableList<EdoDockflowData> _edoEdoDocumentDataNodes = new ObservableList<EdoDockflowData>();

		private bool _currentUserCanEditCounterpartyDetails = false;
		private bool _deliveryPointsConfigured = false;
		private bool _documentsConfigured = false;
		private bool _edoDocumentsLoaded = false;
		private bool _edoDocumentsHasNextPage = false;
		private int _edoDocumentsCurrentPage = 0;
		private Organization _vodovozOrganization;
		private bool _disableClosingDeliveriesMailingInitValue;
		private EdoDockflowData _selectedEdoDockflowData;

		public ThreadDataLoader<EmailRow> EmailDataLoader { get; private set; }

		public virtual ICounterpartyJournalFactory CounterpartySelectorFactory =>
			_counterpartySelectorFactory ?? (_counterpartySelectorFactory = new CounterpartyJournalFactory());

		#region Список каналов сбыта

		private GenericObservableList<SalesChannelSelectableNode> _salesChannels = new GenericObservableList<SalesChannelSelectableNode>();

		private GenericObservableList<SalesChannelSelectableNode> SalesChannels
		{
			get => _salesChannels;
			set
			{
				UnsubscribeOnCheckChanged();
				_salesChannels = value;
				SubscribeOnCheckChanged();
			}
		}

		private void UnsubscribeOnCheckChanged()
		{
			foreach(SalesChannelSelectableNode selectableSalesChannel in SalesChannels)
			{
				selectableSalesChannel.PropertyChanged -= OnStatusCheckChanged;
			}
		}

		private void SubscribeOnCheckChanged()
		{
			foreach(SalesChannelSelectableNode selectableSalesChannel in SalesChannels)
			{
				selectableSalesChannel.PropertyChanged += OnStatusCheckChanged;
			}
		}

		private void OnStatusCheckChanged(object sender, PropertyChangedEventArgs e)
		{
			var salesChannelSelectableNode = sender as SalesChannelSelectableNode;

			if(salesChannelSelectableNode.Selected)
			{
				if(Entity.SalesChannels.All(x => x.Id != salesChannelSelectableNode.Id))
				{
					Entity.SalesChannels.Add(UoW.Session.Get<SalesChannel>(salesChannelSelectableNode.Id));
				}
			}
			else
			{
				var salesChannelToRemove = Entity.SalesChannels.FirstOrDefault(x => x.Id == salesChannelSelectableNode.Id);
				if(salesChannelToRemove != null)
				{
					Entity.SalesChannels.Remove(salesChannelToRemove);
				}
			}
		}

		#endregion

		public event EventHandler<CurrentObjectChangedArgs> CurrentObjectChanged;
		public event PropertyChangedEventHandler PropertyChanged;

		public PanelViewType[] InfoWidgets => new[] { PanelViewType.CounterpartyView };

		public Counterparty Counterparty => UoWGeneric.Root;

		private bool CanEdit => permissionResult.CanUpdate || permissionResult.CanCreate && Entity.Id == 0;

		public override bool HasChanges
		{
			get
			{
				if(_hasSaveFailed)
				{
					return false;
				}

				_phonesViewModel.RemoveEmpty();
				emailsView.ViewModel.RemoveEmpty();
				return base.HasChanges;
			}
			set => base.HasChanges = value;
		}

		#region IAskSaveOnCloseViewModel

		public bool AskSaveOnClose => !_hasSaveFailed && CanEdit;

		#endregion

		public CounterpartyDlg()
		{
			Build();
			UoWGeneric = ServicesConfig.UnitOfWorkFactory.CreateWithNewRoot<Counterparty>();
			ConfigureDlg();
		}

		public CounterpartyDlg(int id)
		{
			Build();
			UoWGeneric = ServicesConfig.UnitOfWorkFactory.CreateForRoot<Counterparty>(id);
			ConfigureDlg();
		}

		public CounterpartyDlg(Counterparty sub) : this(sub.Id)
		{
		}

		public CounterpartyDlg(NewCounterpartyParameters parameters)
		{
			Build();
			UoWGeneric = ServicesConfig.UnitOfWorkFactory.CreateWithNewRoot<Counterparty>();

			Entity.Name = parameters.Name;
			Entity.FullName = parameters.FullName;
			Entity.INN = parameters.INN;
			Entity.KPP = parameters.KPP;
			Entity.PaymentMethod = parameters.PaymentMethod;
			Entity.TypeOfOwnership = parameters.TypeOfOwnership;
			Entity.PersonType = parameters.PersonType;

			if(!(string.IsNullOrWhiteSpace(parameters.CounterpartyCorrespondentAcc)
				|| string.IsNullOrWhiteSpace(parameters.CounterpartyCurrentAcc)
				|| string.IsNullOrWhiteSpace(parameters.CounterpartyBank)
				|| string.IsNullOrWhiteSpace(parameters.CounterpartyBik)))
			{
				var bank = FillBank(parameters);
				var account = new Account { Number = parameters.CounterpartyCurrentAcc, InBank = bank };
				Entity.AddAccount(account);
			}

			ConfigureDlg();
		}

		public CounterpartyDlg(IEntityUoWBuilder uowBuilder, IUnitOfWorkFactory unitOfWorkFactory)
		{
			Build();
			UoWGeneric = uowBuilder.CreateUoW<Counterparty>(unitOfWorkFactory);
			ConfigureDlg();
		}

		public CounterpartyDlg(Phone phone)
		{
			Build();
			UoWGeneric = ServicesConfig.UnitOfWorkFactory.CreateWithNewRoot<Counterparty>();
			phone.Counterparty = Entity;
			Entity.Phones.Add(phone);
			ConfigureDlg();
		}

		private Employee CurrentEmployee =>
			_currentEmployee ?? (_currentEmployee = _employeeService.GetEmployeeForUser(UoW, _currentUserId));

		public string RevenueStatusInformation =>
			$"Статус ликвидации: " +
			(Entity.RevenueStatus.HasValue
				? $"{Entity.RevenueStatus.Value.GetEnumDisplayName()} {(Entity.RevenueStatusDate.HasValue ? $"c {Entity.RevenueStatusDate:d}" : "")}"
				: "Неизвестен");

		private void ConfigureDlg()
		{
			var roboatsSettings = _lifetimeScope.Resolve<IRoboatsSettings>();
			_edoSettings = _lifetimeScope.Resolve<IEdoSettings>();
			_counterpartySettings = _lifetimeScope.Resolve<ICounterpartySettings>();
			_counterpartyService = _lifetimeScope.Resolve<ICounterpartyService>();
			_deleteEntityService = _lifetimeScope.Resolve<IDeleteEntityService>();
			_currentPermissionService = _lifetimeScope.Resolve<ICurrentPermissionService>();
			_edoService = _lifetimeScope.Resolve<IEdoService>();
			_unitOfWorkFactory = _lifetimeScope.Resolve<IUnitOfWorkFactory>();
			_attachmentsViewModelFactory = _lifetimeScope.Resolve<IAttachedFileInformationsViewModelFactory>();
			_counterpartyFileStorageService = _lifetimeScope.Resolve<ICounterpartyFileStorageService>();
			_counterpartyEdoAccountController = _lifetimeScope.Resolve<ICounterpartyEdoAccountController>();
			_generalSettings = _lifetimeScope.Resolve<IGeneralSettings>();
			_orderRepository = _lifetimeScope.Resolve<IOrderRepository>();

			var roboatsFileStorageFactory = new RoboatsFileStorageFactory(roboatsSettings, ServicesConfig.CommonServices.InteractiveService, ErrorReporter.Instance);
			var fileDialogService = new FileDialogService();
			var roboatsViewModelFactory = new RoboatsViewModelFactory(roboatsFileStorageFactory, fileDialogService, ServicesConfig.CommonServices.CurrentPermissionService);
			_roboatsJournalsFactory = new RoboatsJournalsFactory(ServicesConfig.UnitOfWorkFactory, ServicesConfig.CommonServices, roboatsViewModelFactory, NavigationManager, _deleteEntityService, _currentPermissionService);
			_edoOperatorsJournalFactory = new EdoOperatorsJournalFactory(ServicesConfig.UnitOfWorkFactory);
			_emailSettings = _lifetimeScope.Resolve<IEmailSettings>();
			_trueMarkApiClient = _lifetimeScope.Resolve<ITrueMarkApiClient>();

			buttonSave.Sensitive = CanEdit;
			btnCancel.Clicked += (sender, args) => OnCloseTab(false, CloseSource.Cancel);

			notebook1.CurrentPage = 0;
			notebook1.ShowTabs = false;
			radioSpecialDocFields.Visible = Entity.UseSpecialDocFields;
			rbnPrices.Toggled += OnRbnPricesToggled;

			_currentUserCanEditCounterpartyDetails =
				UoW.IsNew || ServicesConfig.CommonServices.PermissionService.ValidateUserPresetPermission(
					"can_edit_counterparty_details", _currentUserId);

			if(UoWGeneric.Root.CounterpartyContracts == null)
			{
				UoWGeneric.Root.CounterpartyContracts = new List<CounterpartyContract>();
			}

			_vodovozOrganization = UoW.GetById<Organization>(_organizationSettings.VodovozOrganizationId);

			ConfigureTabInfo();
			ConfigureTabContacts();
			ConfigureTabProxies();
			ConfigureTabContracts();
			ConfigureTabRequisites();
			ConfigureTabTags();
			ConfigureTabSpecialFields();
			ConfigureTabPrices();
			ConfigureTabFixedPrices();
			CongigureTabEdo();
			ConfigureValidationContext();
			ConfigureTabEdoContainers();

			//make actions menu
			var menu = new Menu();

			var menuItem = new MenuItem("Все заказы контрагента");
			menuItem.Activated += OnAllCounterpartyOrdersActivated;
			menu.Add(menuItem);

			var menuItemFixedPrices = new MenuItem("Фикс. цены для самовывоза");
			menuItemFixedPrices.Activated += (s, e) => OpenFixedPrices();
			menu.Add(menuItemFixedPrices);

			var menuComplaint = new MenuItem("Рекламации контрагента");
			menuComplaint.Activated += OnCounterpartyComplaintsActivated;
			menu.Add(menuComplaint);

			menuActions.Menu = menu;
			menu.ShowAll();

			menuActions.Sensitive = !UoWGeneric.IsNew;

			datatable4.Sensitive = _currentUserCanEditCounterpartyDetails && CanEdit;

			Entity.PropertyChanged += OnEntityPropertyChanged;

			ConfigureClientReferEntityEntry();
			ConfigureDelayDaysFromGeneralSettings();
		}

		private void InitializeEdoAccountsWidget()
		{
			_counterpartyEdoAccountController.AddDefaultEdoAccountsToCounterparty(Entity);
			
			_counterpartyEdoAccountsViewModel = _lifetimeScope.Resolve<CounterpartyEdoAccountsViewModel>(
				new TypedParameter(typeof(IUnitOfWork), UoW),
				new TypedParameter(typeof(Counterparty), Entity),
				new TypedParameter(typeof(ITdiTab), this)
			);
			
			var accountsView = new CounterpartyEdoAccountsView(_counterpartyEdoAccountsViewModel);
			vboxEdoAccounts.Add(accountsView);
			accountsView.Show();
		}

		private void ConfigureClientReferEntityEntry()
		{
			var builder = new LegacyEEVMBuilderFactory<Counterparty>(
				this,
				Entity,
				UoW,
				Startup.MainWin.NavigationManager,
				_lifetimeScope);


			entityentryClientRefer.ViewModel = builder.ForProperty(x => x.Referrer)
				.UseTdiEntityDialog()
				.UseViewModelJournalAndAutocompleter<CounterpartyJournalViewModel>()
				.Finish();
			entityentryClientRefer.ViewModel.DisposeViewModel = false;
		}

		private void ConfigureDelayDaysFromGeneralSettings()
		{
			if(Entity.Id != 0)
			{
				return;
			}

			Entity.DelayDaysForBuyers = _generalSettings.DefaultPaymentDeferment;
		}
		
		private void OnEntityPropertyChanged(object sender, PropertyChangedEventArgs e)
		{
			if(e.PropertyName == nameof(Entity.SalesManager)
				|| e.PropertyName == nameof(Entity.Accountant)
				|| e.PropertyName == nameof(Entity.BottlesManager))
			{
				CurrentObjectChanged?.Invoke(this, new CurrentObjectChangedArgs(Entity));
				return;
			}

			if(e.PropertyName == nameof(Entity.CounterpartyType))
			{
				if(Entity.CounterpartyType != CounterpartyType.AdvertisingDepartmentClient)
				{
					Entity.CounterpartySubtype = null;

					return;
				}

				if(Entity.CounterpartySubtype is null)
				{
					var barterSubtype = UoW.GetById<CounterpartySubtype>(1);

					Entity.CounterpartySubtype = barterSubtype;
				}

				return;
			}
			
			if(e.PropertyName == nameof(Entity.RevenueStatus) || e.PropertyName == nameof(Entity.RevenueStatusDate))
			{
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RevenueStatusInformation)));
			}

			if(e.PropertyName == nameof(Entity.CameFrom) && Entity.CameFrom?.Id != _counterpartySettings.ReferFriendPromotionCameFromId)
			{
				Entity.Referrer = null;
			}
			
			if(e.PropertyName == nameof(Entity.PersonType))
			{
				OnPersonTypeChanged();
			}
		}

		private void ConfigureTabInfo()
		{			
			ylabelRevenueStatus.Binding
				.AddBinding(this, dlg => dlg.RevenueStatusInformation, w => w.Text)
				.AddFuncBinding(dlg => dlg.Entity.PersonType == PersonType.legal, w => w.Visible)
				.InitializeFromSource();

			enumPersonType.Sensitive = _currentUserCanEditCounterpartyDetails && CanEdit;
			enumPersonType.ItemsEnum = typeof(PersonType);
			enumPersonType.Binding.AddBinding(Entity, s => s.PersonType, w => w.SelectedItemOrNull).InitializeFromSource();
			enumPersonType.ChangedByUser += OnEnumPersonTypeChangedByUser;

			yEnumCounterpartyType.ItemsEnum = typeof(CounterpartyType);
			yEnumCounterpartyType.Binding
				.AddBinding(Entity, c => c.CounterpartyType, w => w.SelectedItemOrNull)
				.InitializeFromSource();
			yEnumCounterpartyType.Sensitive = CanEdit;
			yEnumCounterpartyType.Changed += OnEnumCounterpartyTypeChanged;
			yEnumCounterpartyType.ChangedByUser += OnEnumCounterpartyTypeChangedByUser;
			OnEnumCounterpartyTypeChanged(this, EventArgs.Empty);

			var vm = new LegacyEEVMBuilderFactory<Counterparty>(this, Entity, UoW, NavigationManager, _lifetimeScope)
				.ForProperty(x => x.CounterpartySubtype)
				.UseViewModelJournalAndAutocompleter<SubtypesJournalViewModel>()
				.UseViewModelDialog<SubtypeViewModel>()
				.Finish();

			SubtypeEntryViewModel = vm;

			entryCounterpartySubtype.ViewModel = SubtypeEntryViewModel;

			yhboxCounterpartySubtype.Binding
				.AddFuncBinding<Counterparty>(
					Entity,
					e => e.CounterpartyType == CounterpartyType.AdvertisingDepartmentClient,
					w => w.Visible)
				.InitializeFromSource();

			if((Entity.Id == 0 && permissionResult.CanCreate)
				|| (Entity.Id > 0
					&& ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission(
						"can_change_delay_days_for_buyers_and_chain_store")
					&& permissionResult.CanUpdate))
			{
				checkIsChainStore.Sensitive = true;
				DelayDaysForBuyerValue.Sensitive = true;
			}
			else
			{
				checkIsChainStore.Sensitive = false;
				DelayDaysForBuyerValue.Sensitive = false;
			}

			checkIsChainStore.Toggled += CheckIsChainStoreOnToggled;
			checkIsChainStore.Binding
				.AddBinding(Entity, e => e.IsChainStore, w => w.Active)
				.InitializeFromSource();

			ycheckIsArchived.Binding
				.AddBinding(Entity, e => e.IsArchive, w => w.Active)
				.InitializeFromSource();
			SetSensitivityByPermission("can_arc_counterparty_and_deliverypoint", ycheckIsArchived);

			lblVodovozNumber.Visible = false;

			hboxCameFrom.Visible = (Entity.Id != 0 && Entity.CameFrom != null) || Entity.Id == 0 || _canEditClientRefer;
			
			
			
			yhboxReferrer.Binding.AddSource(Entity)
				.AddFuncBinding(e => 
						(e.CameFrom != null && e.CameFrom.Id == _counterpartySettings.ReferFriendPromotionCameFromId),
					w => w.Visible)
				.AddFuncBinding(e =>
						(e.Id == 0 && CanEdit)
						|| _canEditClientRefer,
					w => w.Sensitive)
				.InitializeFromSource();

			ySpecCmbCameFrom.SetRenderTextFunc<ClientCameFrom>(f => f.Name);

			ySpecCmbCameFrom.Sensitive = (Entity.Id == 0 && CanEdit) || _canEditClientRefer;
			ySpecCmbCameFrom.ItemsList = _counterpartyRepository.GetPlacesClientCameFrom(
				UoW,
				Entity.CameFrom == null || !Entity.CameFrom.IsArchive
			);

			ySpecCmbCameFrom.Binding
				.AddBinding(Entity, f => f.CameFrom, w => w.SelectedItem)
				.InitializeFromSource();

			ycheckIsForRetail.Binding
				.AddBinding(Entity, e => e.IsForRetail, w => w.Active)
				.InitializeFromSource();
			ycheckIsForRetail.Sensitive = CanEdit;

			ycheckIsForSalesDepartment.Binding
				.AddBinding(Entity, e => e.IsForSalesDepartment, w => w.Active)
				.InitializeFromSource();
			ycheckIsForSalesDepartment.Sensitive = CanEdit;

			ycheckNoPhoneCall.Binding
				.AddBinding(Entity, e => e.NoPhoneCall, w => w.Active)
				.InitializeFromSource();
			SetSensitivityByPermission("user_can_activate_no_phone_call_in_counterparty", ycheckNoPhoneCall);
			ycheckNoPhoneCall.Visible = Entity.IsForRetail;

			DelayDaysForBuyerValue.Binding
				.AddBinding(Entity, e => e.DelayDaysForBuyers, w => w.ValueAsInt)
				.InitializeFromSource();
			
			yspinDelayDaysForTechProcessing.Binding
				.AddBinding(Entity, e => e.TechnicalProcessingDelay, w => w.ValueAsInt)
				.InitializeFromSource();
			yspinDelayDaysForTechProcessing.Sensitive = CanEdit;

			entryFIO.Binding
				.AddBinding(Entity, e => e.Name, w => w.Text)
				.InitializeFromSource();
			entryFIO.Sensitive = false;

			yhboxPersonFullName.Binding
				.AddFuncBinding(Entity, e => e.TypeOfOwnership == "ИП" || e.PersonType == PersonType.natural, w => w.Visible)
				.InitializeFromSource();

			ylabelPersonFullName.Binding
				.AddFuncBinding(Entity, e => e.TypeOfOwnership == "ИП" || e.PersonType == PersonType.natural, w => w.Visible)
				.InitializeFromSource();

			yentrySurname.Binding
				.AddBinding(Entity, e => e.Surname, w => w.Text)
				.InitializeFromSource();

			yentryFirstName.Binding
				.AddBinding(Entity, e => e.FirstName, w => w.Text)
				.InitializeFromSource();

			yentryPatronymic.Binding
				.AddBinding(Entity, e => e.Patronymic, w => w.Text)
				.InitializeFromSource();

			yentrySurname.Changed += OnEntryPersonNamePartChanged;
			yentryFirstName.Changed += OnEntryPersonNamePartChanged;
			yentryPatronymic.Changed += OnEntryPersonNamePartChanged;

			comboboxOpf.Sensitive = (_currentUserCanEditCounterpartyDetails || Entity.TypeOfOwnership is null) && CanEdit;
			FillComboboxOpf();
			comboboxOpf.Changed += ComboboxOpfChanged;

			yentryOrganizationName.Sensitive = _currentUserCanEditCounterpartyDetails && CanEdit;
			yentryOrganizationName.Binding.AddBinding(Entity, s => s.Name, t => t.Text).InitializeFromSource();
			yentryOrganizationName.Binding.AddFuncBinding(Entity, s => s.TypeOfOwnership != "ИП", t => t.Sensitive).InitializeFromSource();

			entryFullName.Sensitive = _currentUserCanEditCounterpartyDetails && CanEdit;
			entryFullName.Binding
				.AddBinding(Entity, e => e.FullName, w => w.Text)
				.AddFuncBinding(s => s.TypeOfOwnership != "ИП", w => w.Sensitive)
				.InitializeFromSource();

			entryMainCounterparty
				.SetEntityAutocompleteSelectorFactory(CounterpartySelectorFactory.CreateCounterpartyAutocompleteSelectorFactory(_lifetimeScope));
			entryMainCounterparty.Binding
				.AddBinding(Entity, e => e.MainCounterparty, w => w.Subject)
				.InitializeFromSource();
			entryMainCounterparty.Sensitive = CanEdit;

			entryPreviousCounterparty
				.SetEntityAutocompleteSelectorFactory(CounterpartySelectorFactory.CreateCounterpartyAutocompleteSelectorFactory(_lifetimeScope));
			entryPreviousCounterparty.Binding
				.AddBinding(Entity, e => e.PreviousCounterparty, w => w.Subject)
				.InitializeFromSource();
			entryPreviousCounterparty.Sensitive = CanEdit;

			enumPayment.ItemsEnum = typeof(PaymentType);
			enumPayment.Binding
				.AddBinding(Entity, s => s.PaymentMethod, w => w.SelectedItemOrNull)
				.InitializeFromSource();
			enumPayment.Sensitive = CanEdit;

			enumDefaultDocumentType.ItemsEnum = typeof(DefaultDocumentType);
			enumDefaultDocumentType.Binding
				.AddBinding(Entity, s => s.DefaultDocumentType, w => w.SelectedItemOrNull)
				.InitializeFromSource();
			enumDefaultDocumentType.Sensitive = CanEdit;

			lblTax.Binding
				.AddFuncBinding(Entity, e => e.PersonType == PersonType.legal, w => w.Visible)
				.InitializeFromSource();

			specialListCmbWorksThroughOrganization.ItemsList = UoW.GetAll<Organization>();
			specialListCmbWorksThroughOrganization.Binding
				.AddBinding(Entity, e => e.WorksThroughOrganization, w => w.SelectedItem)
				.InitializeFromSource();
			specialListCmbWorksThroughOrganization.Sensitive = _canSetWorksThroughOrganization && CanEdit;

			specialListCmbWorksThroughOrganization.ItemSelected += (s, e) =>
			{
				Entity.OurOrganizationAccountForBills = null;

				UpdateOurOrganizationSpecialAccountItemList();
			};

			enumTax.ItemsEnum = typeof(TaxType);

			if(Entity.CreateDate != null)
			{
				Enum[] hideEnums = { TaxType.None };
				enumTax.AddEnumToHideList(hideEnums);
			}

			enumTax.Binding.AddSource(Entity)
				.AddBinding(e => e.TaxType, w => w.SelectedItem)
				.AddFuncBinding(e => e.PersonType == PersonType.legal, w => w.Visible)
				.InitializeFromSource();
			enumTax.Sensitive = CanEdit;

			spinMaxCredit.Binding
				.AddBinding(Entity, e => e.MaxCredit, w => w.ValueAsDecimal)
				.InitializeFromSource();
			SetSensitivityByPermission("max_loan_amount", spinMaxCredit);

			dataComment.Binding
				.AddBinding(Entity, e => e.Comment, w => w.Buffer.Text)
				.InitializeFromSource();
			dataComment.Editable = CanEdit;

			// Прикрепляемые документы

			_attachedFileInformationsViewModel = _attachmentsViewModelFactory.CreateAndInitialize<Counterparty, CounterpartyFileInformation>(
				UoW,
				Entity,
				_counterpartyFileStorageService,
				_cancellationTokenSource.Token,
				Entity.AddFileInformation,
				Entity.RemoveFileInformation);

			_attachedFileInformationsViewModel.ReadOnly = !CanEdit;

			smallfileinformationsview.ViewModel = _attachedFileInformationsViewModel;

			chkNeedNewBottles.Binding
				.AddBinding(Entity, e => e.NewBottlesNeeded, w => w.Active)
				.InitializeFromSource();
			chkNeedNewBottles.Sensitive = CanEdit;

			ycheckSpecialDocuments.Binding
				.AddBinding(Entity, e => e.UseSpecialDocFields, w => w.Active)
				.InitializeFromSource();
			ycheckSpecialDocuments.Sensitive = CanEdit;

			ycheckWorkingWithoutSeal.Binding
				.AddBinding(Entity, e => e.IsWorkingWithoutSeal, w => w.Active)
				.InitializeFromSource();
			ycheckWorkingWithoutSeal.Sensitive = CanEdit;

			ycheckAlwaysPrintInvoice.Binding
				.AddBinding(Entity, e => e.AlwaysPrintInvoice, w => w.Active)
				.InitializeFromSource();
			ycheckAlwaysPrintInvoice.Sensitive = CanEdit;

			ycheckAlwaysSendReceitps.Binding
				.AddBinding(Entity, e => e.AlwaysSendReceipts, w => w.Active)
				.InitializeFromSource();
			ycheckAlwaysSendReceitps.Visible =
				ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission("can_manage_cash_receipts");
			ycheckAlwaysSendReceitps.Sensitive = CanEdit;

			ycheckExpirationDateControl.Binding
				.AddBinding(Entity, e => e.SpecialExpireDatePercentCheck, w => w.Active)
				.InitializeFromSource();
			ycheckExpirationDateControl.Sensitive = CanEdit;
			yspinExpirationDatePercent.Binding.AddSource(Entity)
				.AddBinding(e => e.SpecialExpireDatePercentCheck, w => w.Visible)
				.AddBinding(e => e.SpecialExpireDatePercent, w => w.ValueAsDecimal)
				.InitializeFromSource();
			yspinExpirationDatePercent.Sensitive = CanEdit;

			ycheckRoboatsExclude.Binding
				.AddBinding(Entity, e => e.RoboatsExclude, w => w.Active)
				.InitializeFromSource();

			ycheckExcludeFromAutoCalls.Binding
				.AddBinding(Entity, e => e.ExcludeFromAutoCalls, w => w.Active)
				.InitializeFromSource();

			ycheckHideDeliveryPointInBill.Binding
				.AddBinding(Entity, e => e.HideDeliveryPointForBill, w => w.Active)
				.InitializeFromSource();

			ycheckbuttonDisableDebtMailing.Binding
				.AddBinding(Entity, e => e.DisableDebtMailing, w => w.Active)
				.InitializeFromSource();
			ycheckbuttonDisableDebtMailing.Sensitive = 
				ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission(CounterpartyPermissions.CanEditDebtNotification);

			ycheckbuttonDisableClosingDeliveriesMailing.Binding
				.AddBinding(Entity, e => e.DisableClosingDeliveriesMailing, w => w.Active)
				.InitializeFromSource();			

			ycheckbuttonDisableClaimMailing.Binding
				.AddBinding(Entity, e => e.DisableClaimMailing, w => w.Active)
				.InitializeFromSource();			

			// Настройка каналов сбыта
			if(Entity.IsForRetail)
			{
				ytreeviewSalesChannels.ColumnsConfig = ColumnsConfigFactory.Create<SalesChannelSelectableNode>()
					.AddColumn("Название").AddTextRenderer(node => node.Name)
					.AddColumn("").AddToggleRenderer(x => x.Selected)
					.Finish();

				SalesChannel salesChannelAlias = null;
				SalesChannelSelectableNode salesChannelSelectableNodeAlias = null;

				var list = UoW.Session.QueryOver(() => salesChannelAlias)
					.SelectList(scList => scList
						.SelectGroup(() => salesChannelAlias.Id).WithAlias(() => salesChannelSelectableNodeAlias.Id)
						.Select(() => salesChannelAlias.Name).WithAlias(() => salesChannelSelectableNodeAlias.Name)
					).TransformUsing(Transformers.AliasToBean<SalesChannelSelectableNode>()).List<SalesChannelSelectableNode>();

				SalesChannels = new GenericObservableList<SalesChannelSelectableNode>(list);

				foreach(var selectableChannel in SalesChannels.Where(x => Entity.SalesChannels.Any(sc => sc.Id == x.Id)))
				{
					selectableChannel.Selected = true;
				}

				ytreeviewSalesChannels.ItemsDataSource = SalesChannels;
				ytreeviewSalesChannels.Sensitive = CanEdit;
			}
			else
			{
				yspinDelayDaysForTechProcessing.Visible = false;
				lblDelayDaysForTechProcessing.Visible = false;
				frame2.Visible = false;
				frame3.Visible = false;
				label46.Visible = false;
				label47.Visible = false;
				label48.Visible = false;
				label49.Visible = false;
			}

			SetVisibilityForCloseDeliveryComments();
			UpdateCounterpartyClassificationValues();
			AddBonusesBalanceLabel();

			logisticsRequirementsView.ViewModel = new LogisticsRequirementsViewModel(Entity.LogisticsRequirements ?? new LogisticsRequirements(), _commonServices);
			logisticsRequirementsView.ViewModel.Entity.PropertyChanged += OnLogisticsRequirementsSelectionChanged;

			_disableClosingDeliveriesMailingInitValue = Entity.DisableClosingDeliveriesMailing;
		}

		private void OnPersonTypeChanged()
		{
			if(Entity.Id != 0)
			{
				return;
			}

			Entity.DelayDaysForBuyers = Entity.PersonType == PersonType.legal ? 7 : 0;
		}

		private void UpdateCounterpartyClassificationValues()
		{
			var classification =
				(from c in UoW.GetAll<CounterpartyClassification>()
				 join s in UoW.GetAll<CounterpartyClassificationCalculationSettings>()
				 on c.ClassificationCalculationSettingsId equals s.Id
				 where c.CounterpartyId == Entity.Id
				 orderby c.Id descending
				 select new
				 {
					 ClassificationValue = $"{c.ClassificationByBottlesCount}{c.ClassificationByOrdersCount}",
					 BottlesCount = $"{c.BottlesPerMonthAverageCount} бут/мес",
					 TurnoverSum = $"{c.MoneyTurnoverPerMonthAverageSum} руб/мес",
					 OrdersCount = $"{c.OrdersPerMonthAverageCount} зак/мес",
					 CalculationDate = $"{s.SettingsCreationDate:dd.MM.yyyy}"
				 })
				 .FirstOrDefault();

			ylabelClassificationValue.Text = 
				$"{classification?.ClassificationValue ?? "Новый"}";

			ylabelClassificationBottlesCount.Text = 
				$"Кол-во бут. 19л: {classification?.BottlesCount ?? "не рассчитывалось"}";

			ylabelClassificationTurnoverSum.Text = 
				$"Оборот (инфо): {classification?.TurnoverSum ?? "не рассчитывалось"}";

			ylabelClassificationOrdersCount.Text = 
				$"Частота покупок: {classification?.OrdersCount ?? "не рассчитывалось"}";

			ylabelClassificationCalculationDate.Text =
				$"Дата последнего пересчёта: {classification?.CalculationDate ?? "не рассчитывалось"}";
		}

		private void AddBonusesBalanceLabel()
		{
			var bonusesBalanceLabel = new yLabel
			{
				Xalign = 0f,
				LabelProp = "Баланс бонусов: загрузка..."
			};

			yhboxClassification.Add(bonusesBalanceLabel);
			var bonusesBalanceChild = (Box.BoxChild)yhboxClassification[bonusesBalanceLabel];
			bonusesBalanceChild.Position = 5;
			bonusesBalanceChild.Expand = false;
			bonusesBalanceChild.Fill = false;
			yhboxClassification.ShowAll();

			LoadBonusesBalanceAsync(bonusesBalanceLabel);
		}

		private async void LoadBonusesBalanceAsync(yLabel bonusesBalanceLabel)
		{
			try
			{
				var balanceService = _lifetimeScope.Resolve<IMindboxBalanceService>();
				var balance = await balanceService
					.GetAsync(Entity.Id, _cancellationTokenSource.Token)
					.ConfigureAwait(false);

				var balanceText = balance.IsAvailable ? balance.Balance.ToString("0.##") : "—";

				Gtk.Application.Invoke((sender, args) =>
				{
					bonusesBalanceLabel.LabelProp = $"Баланс бонусов: {balanceText}";
				});
			}
			catch(Exception exception)
			{
				_logger.Warn(exception, "Не удалось получить баланс бонусов Mindbox для контрагента {CounterpartyId}", Entity.Id);
				Gtk.Application.Invoke((sender, args) =>
				{
					bonusesBalanceLabel.LabelProp = "Баланс бонусов: —";
				});
			}
		}

		private void ConfigureTabContacts()
		{
			_phonesViewModel = _lifetimeScope.Resolve<PhonesViewModel>(new TypedParameter(typeof(IUnitOfWork), UoW));
			_phonesViewModel.Initialize(this, !CanEdit,  Entity.Phones, Entity, true);
			phonesView.ViewModel = _phonesViewModel;

			var emailsViewModel = new EmailsViewModel(
				UoWGeneric,
				Entity.Emails,
				_emailSettings,
				_externalCounterpartyRepository,
				_commonServices,
				Entity.PersonType,
				_emailTypeSettings);
			emailsView.ViewModel = emailsViewModel;
			emailsView.Sensitive = CanEdit;

			var employeeJournalFactory = _lifetimeScope.Resolve<IEmployeeJournalFactory>();
			if(SetSensitivityByPermission("can_set_personal_sales_manager", entrySalesManager))
			{
				entrySalesManager.SetEntityAutocompleteSelectorFactory(GetEmployeeFactoryWithResetFilter(employeeJournalFactory));
			}
			entrySalesManager.Binding
				.AddBinding(Entity, e => e.SalesManager, w => w.Subject)
				.InitializeFromSource();

			if(SetSensitivityByPermission("can_set_personal_accountant", entryAccountant))
			{
				entryAccountant.SetEntityAutocompleteSelectorFactory(GetEmployeeFactoryWithResetFilter(employeeJournalFactory));
			}

			entryAccountant.Binding
				.AddBinding(Entity, e => e.Accountant, w => w.Subject)
				.InitializeFromSource();

			if(SetSensitivityByPermission("can_set_personal_bottles_manager", entryBottlesManager))
			{
				entryBottlesManager.SetEntityAutocompleteSelectorFactory(GetEmployeeFactoryWithResetFilter(employeeJournalFactory));
			}

			entryBottlesManager.CanEditReference = true;
			entryBottlesManager.Binding
				.AddBinding(Entity, e => e.BottlesManager, w => w.Subject)
				.InitializeFromSource();

			//FIXME данный виджет создан с Visible = false и нигде не меняется
			dataentryMainContact.RepresentationModel = new ContactsVM(UoW, Entity);
			dataentryMainContact.Binding
				.AddBinding(Entity, e => e.MainContact, w => w.Subject)
				.InitializeFromSource();

			//FIXME данный виджет создан с Visible = false и нигде не меняется
			dataentryFinancialContact.RepresentationModel = new ContactsVM(UoW, Entity);
			dataentryFinancialContact.Binding
				.AddBinding(Entity, e => e.FinancialContact, w => w.Subject)
				.InitializeFromSource();

			txtRingUpPhones.Binding
				.AddBinding(Entity, e => e.RingUpPhone, w => w.Buffer.Text)
				.InitializeFromSource();
			txtRingUpPhones.Editable = CanEdit;

			treeViewExternalCounterparties.ColumnsConfig = FluentColumnsConfig<PersonalCounterpartyExternalUserInfo>.Create()
				.AddColumn("Код")
					.AddNumericRenderer(x => x.Id)
				.AddColumn("Телефон")
					.AddTextRenderer(x => x.Phone)
				.AddColumn("Идентификатор пользователя")
					.AddTextRenderer(x => x.ExternalId)
				.AddColumn("ИПЗ")
					.AddEnumRenderer(x => x.CounterpartyFrom)
					.Editing(false)
				.Finish();

			treeViewExternalCounterparties.SetItemsSource(_externalCounterpartyRepository.GetPersonalCounterpartyExternalUsersInfo(UoW, Entity.Id));
		}

		private bool SetSensitivityByPermission(string permission, Widget widget)
		{
			return widget.Sensitive = ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission(permission) && CanEdit;
		}

		private IEntityAutocompleteSelectorFactory GetEmployeeFactoryWithResetFilter(IEmployeeJournalFactory employeeJournalFactory)
		{
			var filter = new EmployeeFilterViewModel();
			filter.SetAndRefilterAtOnce(
				x => x.RestrictCategory = EmployeeCategory.office,
				x => x.Status = EmployeeStatus.IsWorking);
			employeeJournalFactory.SetEmployeeFilterViewModel(filter);
			return employeeJournalFactory.CreateEmployeeAutocompleteSelectorFactory();
		}

		private void ConfigureTabRequisites()
		{
			_revenueServiceClient = new RevenueServiceClient(_counterpartySettings.RevenueServiceClientAccessToken);

			btnRequestByInn.Binding
				.AddFuncBinding(Entity, e => !string.IsNullOrWhiteSpace(e.INN), w => w.Sensitive)
				.InitializeFromSource();

			btnRequestByInnAndKpp.Binding
				.AddFuncBinding(Entity, e => !string.IsNullOrWhiteSpace(e.INN) && !string.IsNullOrWhiteSpace(e.KPP), w => w.Sensitive)
				.InitializeFromSource();

			validatedOGRN.ValidationMode = validatedINN.ValidationMode = validatedKPP.ValidationMode = ValidationType.numeric;
			validatedOGRN.MaxLength = CompanyConstants.PrivateBusinessmanOgrnLength;

			validatedOGRN.Binding
				.AddBinding(Entity, e => e.OGRN, w => w.Text)
				.InitializeFromSource();
			validatedOGRN.IsEditable = CanEdit;
			
			dateOGRNPicker.Binding
				.AddBinding(Entity, e => e.OGRNDate, w => w.DateOrNull)
				.InitializeFromSource();
			dateOGRNPicker.IsEditable = CanEdit;

			validatedINN.Binding
				.AddBinding(Entity, e => e.INN, w => w.Text)
				.InitializeFromSource();
			validatedINN.IsEditable = CanEdit;

			yentrySignFIO.Binding
				.AddBinding(Entity, e => e.SignatoryFIO, w => w.Text)
				.InitializeFromSource();
			yentrySignFIO.IsEditable = CanEdit;
			validatedKPP.Binding
				.AddBinding(Entity, e => e.KPP, w => w.Text)
				.InitializeFromSource();
			validatedKPP.IsEditable = CanEdit;
			yentrySignPost.Binding
				.AddBinding(Entity, e => e.SignatoryPost, w => w.Text)
				.InitializeFromSource();
			yentrySignPost.IsEditable = CanEdit;
			entryJurAddress.Binding
				.AddBinding(Entity, e => e.RawJurAddress, w => w.Text)
				.InitializeFromSource();
			entryJurAddress.IsEditable = CanEdit;
			yentrySignBaseOf.Binding
				.AddBinding(Entity, e => e.SignatoryBaseOf, w => w.Text)
				.InitializeFromSource();
			yentrySignBaseOf.IsEditable = CanEdit;

			accountsView.CanEdit = _currentUserCanEditCounterpartyDetails && CanEdit;
			accountsView.SetAccountOwner(UoW, Entity);

			ybuttonCopyAccountDetails.Clicked += OnButtonCopyAccountDetailsClicked;
		}

		private void ConfigureTabProxies()
		{
			proxiesview1.CounterpartyUoW = UoWGeneric;
			proxiesview1.Sensitive = CanEdit;
		}

		private void ConfigureTabContracts()
		{
			counterpartyContractsView.CounterpartyUoW = UoWGeneric;
			counterpartyContractsView.Sensitive = CanEdit;
		}

		private void ConfigureTabTags()
		{
			ytreeviewTags.ColumnsConfig = ColumnsConfigFactory.Create<Tag>()
				.AddColumn("Название").AddTextRenderer(node => node.Name)
				.AddColumn("Цвет").AddTextRenderer()
				.AddSetter((cell, node) => { cell.Markup = $"<span foreground=\"{node.ColorText}\">♥</span>"; })
				.AddColumn("")
				.Finish();

			ytreeviewTags.ItemsDataSource = Entity.ObservableTags;
			buttonAddTag.Sensitive = CanEdit;
			buttonDeleteTag.Sensitive = CanEdit;
		}

		private void UpdateOurOrganizationSpecialAccountItemList()
		{
			if(!Entity.UseSpecialDocFields)
			{
				Entity.OurOrganizationAccountForBills = null;
			}

			var organization = Entity.WorksThroughOrganization ?? _vodovozOrganization;

			speciallistcomboboxSpecialAccount.ShowSpecialStateNot = true;
			speciallistcomboboxSpecialAccount.NameForSpecialStateNot = "По умолчанию";
			speciallistcomboboxSpecialAccount.ItemsList = organization.Accounts;
		}

		private void ConfigureTabSpecialFields()
		{
			enumcomboCargoReceiverSource.ItemsEnum = typeof(CargoReceiverSource);
			enumcomboCargoReceiverSource.Binding
				.AddBinding(Entity, e => e.CargoReceiverSource, w => w.SelectedItem)
				.InitializeFromSource();
			enumcomboCargoReceiverSource.Sensitive = CanEdit;

			yentryCargoReceiver.Binding
				.AddFuncBinding(Entity, e => e.CargoReceiverSource == CargoReceiverSource.Special, w => w.Visible)
				.AddBinding(Entity, e => e.CargoReceiver, w => w.Text)
				.InitializeFromSource();
			yentryCargoReceiver.IsEditable = CanEdit;
			yentryCustomer.Binding
				.AddBinding(Entity, e => e.SpecialCustomer, w => w.Text)
				.InitializeFromSource();
			yentryCustomer.IsEditable = CanEdit;

			UpdateOurOrganizationSpecialAccountItemList();
			speciallistcomboboxSpecialAccount.SetRenderTextFunc<Account>(e => e.Name);
			speciallistcomboboxSpecialAccount.Binding
				.AddBinding(Entity, e => e.OurOrganizationAccountForBills, w => w.SelectedItem)
				.InitializeFromSource();

			#region Особый договор

			entrySpecialContractName.Binding
				.AddBinding(Entity, e => e.SpecialContractName, w => w.Text)
				.InitializeFromSource();
			entrySpecialContractName.IsEditable = CanEdit;

			entrySpecialContractNumber.Binding
				.AddBinding(Entity, e => e.SpecialContractNumber, w => w.Text)
				.InitializeFromSource();
			entrySpecialContractNumber.IsEditable = CanEdit;

			datePickerSpecialContractDate.Binding
				.AddBinding(Entity, e => e.SpecialContractDate, w => w.DateOrNull)
				.InitializeFromSource();
			datePickerSpecialContractDate.IsEditable = CanEdit;

			#endregion

			yentrySpecialKPP.Binding
				.AddBinding(Entity, e => e.PayerSpecialKPP, w => w.Text)
				.InitializeFromSource();
			yentrySpecialKPP.IsEditable = CanEdit;
			yentryGovContract.Binding
				.AddBinding(Entity, e => e.GovContract, w => w.Text)
				.InitializeFromSource();
			yentryGovContract.IsEditable = CanEdit;
			yentrySpecialDeliveryAddress.Binding
				.AddBinding(Entity, e => e.SpecialDeliveryAddress, w => w.Text)
				.InitializeFromSource();
			yentrySpecialDeliveryAddress.IsEditable = CanEdit;

			buttonLoadFromDP.Clicked += OnButtonLoadFromDeliveryPointClicked;
			buttonLoadFromDP.Sensitive = CanEdit;

			yentryOKPO.Binding
				.AddBinding(Entity, e => e.OKPO, w => w.Text)
				.InitializeFromSource();
			yentryOKPO.IsEditable = CanEdit;
			yentryOKDP.Binding
				.AddBinding(Entity, e => e.OKDP, w => w.Text)
				.InitializeFromSource();
			yentryOKDP.IsEditable = CanEdit;

			int?[] docCount = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

			yspeccomboboxTTNCount.ItemsList = docCount;
			yspeccomboboxTorg2Count.ItemsList = docCount;
			yspeccomboboxUPDForNonCashlessCount.ItemsList = docCount;

			yspeccomboboxTorg2Count.Binding
				.AddBinding(Entity, e => e.Torg2Count, w => w.SelectedItem)
				.InitializeFromSource();
			yspeccomboboxTorg2Count.Sensitive = CanEdit;
			yspeccomboboxTTNCount.Binding
				.AddBinding(Entity, e => e.TTNCount, w => w.SelectedItem)
				.InitializeFromSource();
			yspeccomboboxTTNCount.Sensitive = CanEdit;
			yspeccomboboxUPDForNonCashlessCount.Binding
				.AddBinding(Entity, e => e.UPDCount, w => w.SelectedItem)
				.InitializeFromSource();
			yspeccomboboxUPDForNonCashlessCount.Sensitive = CanEdit;

			if(Entity.IsForRetail)
			{
				yspeccomboboxUPDCount.ItemsList = docCount;
				yspeccomboboxTorg12Count.ItemsList = docCount;
				yspeccomboboxShetFacturaCount.ItemsList = docCount;
				yspeccomboboxCarProxyCount.ItemsList = docCount;

				yspeccomboboxUPDCount.Binding
					.AddBinding(Entity, e => e.AllUPDCount, w => w.SelectedItem)
					.InitializeFromSource();
				yspeccomboboxUPDCount.Sensitive = CanEdit;
				yspeccomboboxTorg12Count.Binding
					.AddBinding(Entity, e => e.Torg12Count, w => w.SelectedItem)
					.InitializeFromSource();
				yspeccomboboxTorg12Count.Sensitive = CanEdit;
				yspeccomboboxShetFacturaCount.Binding
					.AddBinding(Entity, e => e.ShetFacturaCount, w => w.SelectedItem)
					.InitializeFromSource();
				yspeccomboboxShetFacturaCount.Sensitive = CanEdit;
				yspeccomboboxCarProxyCount.Binding
					.AddBinding(Entity, e => e.CarProxyCount, w => w.SelectedItem)
					.InitializeFromSource();
				yspeccomboboxCarProxyCount.Sensitive = CanEdit;
			}
			else
			{
				yspeccomboboxUPDCount.Visible = false;
				yspeccomboboxTorg12Count.Visible = false;
				yspeccomboboxShetFacturaCount.Visible = false;
				yspeccomboboxCarProxyCount.Visible = false;
			}

			ytreeviewSpecialNomenclature.ColumnsConfig = ColumnsConfigFactory.Create<SpecialNomenclature>()
				.AddColumn("№").AddTextRenderer(node => node.Nomenclature != null ? node.Nomenclature.Id.ToString() : "0")
				.AddColumn("ТМЦ").AddTextRenderer(node => node.Nomenclature != null ? node.Nomenclature.Name : string.Empty)
				.AddColumn("Код").AddNumericRenderer(node => node.SpecialId).Adjustment(new Adjustment(0, 0, 1000000, 1, 1, 1)).Editing()
				.Finish();
			ytreeviewSpecialNomenclature.Binding
				.AddBinding(Entity, e => e.SpecialNomenclatures, w => w.ItemsDataSource)
				.InitializeFromSource();
			ytreeviewSpecialNomenclature.Sensitive = CanEdit;

			ybuttonAddNom.Sensitive = CanEdit;
			ybuttonRemoveNom.Sensitive = CanEdit;
		}

		private void ConfigureTabDeliveryPoints()
		{
			deliveryPointsManagementView.Counterparty = Entity;
		}

		private void ConfigureTabDocuments()
		{
			counterpartydocumentsview.Config(UoWGeneric, Entity);
			counterpartydocumentsview.Sensitive = CanEdit;
		}

		private void ConfigureTabPrices()
		{
			supplierPricesWidget.ViewModel =
				new SupplierPricesWidgetViewModel(
					Entity,
					UoW,
					this,
					ServicesConfig.CommonServices,
					NavigationManager as ITdiCompatibilityNavigation);
			supplierPricesWidget.Sensitive = CanEdit;
		}

		private void ConfigureTabFixedPrices()
		{
			var fixedPriceController = _lifetimeScope.Resolve<INomenclatureFixedPriceController>();
			var fixedPricesModel = new CounterpartyFixedPricesModel(UoW, Entity, fixedPriceController);
			var fixedPricesViewModel = new FixedPricesViewModel(UoW, fixedPricesModel, this, NavigationManager, _lifetimeScope);
			fixedpricesview.ViewModel = fixedPricesViewModel;
			SetSensitivityByPermission("can_edit_counterparty_fixed_prices", fixedpricesview);
		}

		private void ConfigureValidationContext()
		{
			_validationContext = _validationContextFactory.CreateNewValidationContext(Entity);
		}

		private void ConfigureTabEmails()
		{
			if(EmailDataLoader != null)
			{
				return;
			}

			_emailLastScrollPosition = 0;
			EmailDataLoader = new ThreadDataLoader<EmailRow>(ServicesConfig.UnitOfWorkFactory) { PageSize = 50 };
			EmailDataLoader.AddQuery(EmailItemsSourceQueryFunction);

			ytreeviewEmails.ColumnsConfig = FluentColumnsConfig<EmailRow>.Create()
				.AddColumn("Дата отправки").AddTextRenderer(x => x.Date.ToString())
				.AddColumn("Тип письма").AddTextRenderer(x => x.Type.GetEnumTitle())
				.AddColumn("Статус").AddTextRenderer(x => x.State.GetEnumTitle())
				.AddColumn("Тема письма").AddTextRenderer(x => x.Subject)
				.Finish();

			EmailDataLoader.ItemsListUpdated += (sender, args) =>
			{
				Gtk.Application.Invoke((s, arg) =>
				{
					ytreeviewEmails.ItemsDataSource = EmailDataLoader.Items;
					GtkHelper.WaitRedraw();
					ytreeviewEmails.Vadjustment.Value = _emailLastScrollPosition;
				});
			};

			ytreeviewEmails.Vadjustment.ValueChanged += (sender, args) =>
			{
				if(ytreeviewEmails.Vadjustment.Value + ytreeviewEmails.Vadjustment.PageSize < ytreeviewEmails.Vadjustment.Upper)
				{
					return;
				}

				if(EmailDataLoader.HasUnloadedItems)
				{
					_emailLastScrollPosition = ytreeviewEmails.Vadjustment.Value;
					EmailDataLoader.LoadData(true);
				}
			};

			ytreeviewEmails.ItemsDataSource = EmailDataLoader.Items;

			EmailDataLoader.LoadData(false);

			RefreshBulkEmailEventStatus();
		}

		private void CongigureTabEdo()
		{
			InitializeEdoAccountsWidget();
			
			if(!ServicesConfig.CommonServices.CurrentPermissionService.ValidatePresetPermission("can_choise_other_reason_leaving"))
			{
				yEnumCmbReasonForLeaving.AddEnumToHideList(ReasonForLeaving.Other);
			}

			yEnumCmbReasonForLeaving.ItemsEnum = typeof(ReasonForLeaving);
			yEnumCmbReasonForLeaving.Binding
				.AddBinding(Entity, e => e.ReasonForLeaving, w => w.SelectedItem)
				.InitializeFromSource();

			yEnumCmbReasonForLeaving.ChangedByUser += (s, e) =>
			{
				var isInnRequired = string.IsNullOrWhiteSpace(Entity.INN) &&
									(Entity.ReasonForLeaving == ReasonForLeaving.Resale
									 || Entity.ReasonForLeaving == ReasonForLeaving.Tender
									 || (Entity.ReasonForLeaving == ReasonForLeaving.ForOwnNeeds
										 && Entity.PersonType == PersonType.legal)
									 );

				if(isInnRequired)
				{
					_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Warning, "Заполните ИНН у контрагента!");
				}

				Entity.IsNotSendDocumentsByEdo = Entity.ReasonForLeaving == ReasonForLeaving.Other;
				Entity.IsNotSendEquipmentTransferByEdo = Entity.ReasonForLeaving == ReasonForLeaving.Other;
				_counterpartyEdoAccountsViewModel.RefreshEdoLightsMatrices();
			};

			yChkBtnIsNotSendDocumentsByEdo.Sensitive = false;
			yChkBtnIsNotSendDocumentsByEdo.Binding
				.AddBinding(Entity, e => e.IsNotSendDocumentsByEdo, w => w.Active)
				.InitializeFromSource();

			ycheckbuttonIsNotSendEquipmentTransferByEdo.Sensitive = false;
			ycheckbuttonIsNotSendEquipmentTransferByEdo.Binding
				.AddBinding(Entity, e => e.IsNotSendEquipmentTransferByEdo, w => w.Active)
				.InitializeFromSource();

			yChkBtnNeedSendBillByEdo.Binding
				.AddBinding(Entity, e => e.NeedSendBillByEdo, w => w.Active)
				.InitializeFromSource();

			edoValidatedINN.ValidationMode = ValidationType.numeric;
			edoValidatedINN.Binding
				.AddFuncBinding(Entity,
					e => e.PersonType == PersonType.natural && e.ReasonForLeaving == ReasonForLeaving.Resale,
					w => w.Sensitive)
				.AddBinding(Entity, e => e.INN, w => w.Text)
				.InitializeFromSource();

			ybuttonRegistrationInChestnyZnak.Binding
				.AddFuncBinding(Entity,
					e => e.ReasonForLeaving == ReasonForLeaving.Resale && !string.IsNullOrWhiteSpace(e.INN),
					w => w.Sensitive)
				.InitializeFromSource();

			yEnumCmbRegistrationInChestnyZnak.ItemsEnum = typeof(RegistrationInChestnyZnakStatus);
			yEnumCmbRegistrationInChestnyZnak.Binding
				.AddBinding(Entity, e => e.RegistrationInChestnyZnakStatus, w => w.SelectedItem)
				.InitializeFromSource();
			yEnumCmbRegistrationInChestnyZnak.Sensitive = false;

			yEnumCmbSendUpdInOrderStatus.ItemsEnum = typeof(OrderStatusForSendingUpd);
			yEnumCmbSendUpdInOrderStatus.Binding
				.AddFuncBinding(Entity,
					e => e.LegalAndHasAnyDefaultAccountAgreedForEdo || e.ReasonForLeaving == ReasonForLeaving.Tender,
					w => w.Sensitive)
				.AddBinding(Entity, e => e.OrderStatusForSendingUpd, w => w.SelectedItem)
				.InitializeFromSource();

			yChkBtnIsPaperlessWorkflow.Binding
				.AddBinding(Entity, e => e.LegalAndHasAnyDefaultAccountAgreedForEdo, w => w.Sensitive)
				.AddBinding(Entity, e => e.IsPaperlessWorkflow, w => w.Active)
				.InitializeFromSource();

			yChkBtnDoNotMixMarkedAndUnmarkedGoodsInOrder.Binding
				.AddBinding(Entity, e => e.DoNotMixMarkedAndUnmarkedGoodsInOrder, w => w.Active)
				.InitializeFromSource();

			_counterpartyEdoAccountsViewModel.RefreshEdoLightsMatrices();
		}

		private void ConfigureTabEdoContainers()
		{
			treeViewEdoDocumentsContainer.ColumnsConfig = FluentColumnsConfig<EdoDockflowData>.Create()
				.AddColumn("Новый\nдокументооборот")
					.AddToggleRenderer(x => x.IsNewDockflow)
					.Editing(false)
				.AddColumn(" Дата \n создания ")
					.AddTextRenderer(x => x.TaxcomDocflowCreationTime == null ? string.Empty : x.TaxcomDocflowCreationTime.Value.ToString("dd.MM.yyyy\nHH:mm"))
				.AddColumn(" Номер \n заказа ")
					.AddTextRenderer(x => x.OrderId == null ? "" : x.OrderId.ToString())
				.AddColumn(" Номер счета б/о \n на предоплату ")
					.AddTextRenderer(x => x.OrderWithoutShipmentForAdvancePaymentId == null ? "" : x.OrderWithoutShipmentForAdvancePaymentId.ToString())
				.AddColumn(" Номер счета б/о \n на долг ")
					.AddTextRenderer(x => x.OrderWithoutShipmentForDebtId == null ? "" : x.OrderWithoutShipmentForDebtId.ToString())
				.AddColumn(" Номер счета б/о \n на постоплату ")
					.AddTextRenderer(x => x.OrderWithoutShipmentForPaymentId == null ? "" : x.OrderWithoutShipmentForPaymentId.ToString())
				.AddColumn(" Код документооборота ")
					.AddTextRenderer(x => x.DocFlowId.HasValue ? x.DocFlowId.ToString() : string.Empty)
				.AddColumn(" Отправленные \n документы ")
					.AddTextRenderer(x => x.DocumentType)
				.AddColumn(" Статус \n документооборота ")
					.AddTextRenderer(x => x.EdoDocFlowStatusString)
				.AddColumn(" Доставлено \n клиенту? ")
					.AddToggleRenderer(x => x.IsReceived)
					.Editing(false)
				.AddColumn(" Описание ошибки ")
					.AddTextRenderer(x => x.ErrorDescription)
					.WrapWidth(500)
				.AddColumn("Статус задачи\nнового документооборота")
					.AddTextRenderer(x => x.EdoTaskStatus.HasValue ? x.EdoTaskStatus.Value.GetEnumTitle() : string.Empty)
				.AddColumn("Статус документа\nнового документооборота")
					.AddTextRenderer(x => x.EdoDocumentStatus.HasValue ? x.EdoDocumentStatus.Value.GetEnumTitle() : string.Empty)
				.AddColumn("")
				.Finish();

			treeViewEdoDocumentsContainer.ItemsDataSource = _edoEdoDocumentDataNodes;

			treeViewEdoDocumentsContainer.Binding
				.AddBinding(this, dlg => dlg.SelectedEdoDockflowData, w => w.SelectedRow)
				.InitializeFromSource();

			ybuttonEdoDocementsUpdate.Clicked += (s, e) => UpdateEdoDocumentDataNodes(_edoDocumentsCurrentPage);
			ConfigureEdoDocumentsPagination();
			ConfigureEdoDocumentActionsPanel();
		}

		private void ConfigureEdoDocumentActionsPanel()
		{
			_edoInOrderDocumentActionsViewModel = _lifetimeScope.Resolve<EdoInOrderDocumentActionsViewModel>();
			_edoRequestCreatedEventPublisher = _lifetimeScope.Resolve<IEdoRequestCreatedEventPublisher>();

			edoinorderactionsview.ViewModel = _edoInOrderDocumentActionsViewModel;

			ybuttonEdoDocumentsSendAllUnsent.Clicked += OnYButtonEdoDocumentsSendAllUnsentClicked;
		}		

		private void ConfigureEdoDocumentsPagination()
		{
			ybuttonEdoDocumentsPreviousPage.Clicked += (s, e) =>
			{
				if(_edoDocumentsCurrentPage == 0)
				{
					return;
				}

				UpdateEdoDocumentDataNodes(_edoDocumentsCurrentPage - 1);
			};

			ybuttonEdoDocumentsNextPage.Clicked += (s, e) =>
			{
				if(!_edoDocumentsHasNextPage)
				{
					return;
				}

				UpdateEdoDocumentDataNodes(_edoDocumentsCurrentPage + 1);
			};

			UpdateEdoDocumentsPaginationControls();
		}

		private void UpdateEdoDocumentDataNodes(int pageNumber = 0)
		{
			var totalStopwatch = Stopwatch.StartNew();
			var stepStopwatch = Stopwatch.StartNew();
			_edoEdoDocumentDataNodes.Clear();

			var pageStartIndex = pageNumber * _edoDocumentsPageSize;
			// Источники старого и нового ЭДО разные, поэтому для общей сортировки страницы нужен префикс из каждого источника.
			var documentsToFetch = pageStartIndex + _edoDocumentsPageSize + 1;
			IList<EdoDockflowData> newEdoDocuments;
			IList<EdoDockflowData> oldEdoDocuments;

			using(var uow = ServicesConfig.UnitOfWorkFactory.CreateWithoutRoot("Документы по ЭДО, диалог клиента"))
			{
				newEdoDocuments = _edoDocflowRepository.GetEdoDocflowDataByClientId(uow, Entity.Id, documentsToFetch);
				_logger.Info(
					"Загрузка новых документов ЭДО клиента {CounterpartyId}, страница {Page}, запрошено {Requested}, получено {Count}: {Elapsed}",
					Entity.Id,
					pageNumber + 1,
					documentsToFetch,
					newEdoDocuments.Count,
					stepStopwatch.Elapsed);

				stepStopwatch.Restart();
				oldEdoDocuments = _edoDocflowRepository.GetOldEdoDocflowDataByClientId(uow, Entity.Id, documentsToFetch);
				_logger.Info(
					"Загрузка старых документов ЭДО клиента {CounterpartyId}, страница {Page}, запрошено {Requested}, получено {Count}: {Elapsed}",
					Entity.Id,
					pageNumber + 1,
					documentsToFetch,
					oldEdoDocuments.Count,
					stepStopwatch.Elapsed);
			}

			stepStopwatch.Restart();
			var documents = newEdoDocuments.Concat(oldEdoDocuments).ToList();

			var pageDocuments = documents
				.OrderByDescending(x => x.TaxcomDocflowCreationTime ?? x.EdoRequestCreationTime)
				.Skip(pageStartIndex)
				.Take(_edoDocumentsPageSize + 1)
				.ToList();
			_logger.Info(
				"Сортировка и выбор страницы документов ЭДО клиента {CounterpartyId}, страница {Page}, всего в памяти {TotalCount}, строк страницы {PageCount}: {Elapsed}",
				Entity.Id,
				pageNumber + 1,
				documents.Count,
				pageDocuments.Count,
				stepStopwatch.Elapsed);

			_edoDocumentsCurrentPage = pageNumber;
			_edoDocumentsHasNextPage = pageDocuments.Count > _edoDocumentsPageSize;

			stepStopwatch.Restart();
			foreach(var document in pageDocuments.Take(_edoDocumentsPageSize))
			{
				_edoEdoDocumentDataNodes.Add(document);
			}
			_logger.Info(
				"Заполнение таблицы документов ЭДО клиента {CounterpartyId}, страница {Page}, строк {RowsCount}: {Elapsed}",
				Entity.Id,
				pageNumber + 1,
				_edoEdoDocumentDataNodes.Count,
				stepStopwatch.Elapsed);

			_edoDocumentsLoaded = true;
			UpdateEdoDocumentsPaginationControls();
			_logger.Info(
				"Полная загрузка страницы документов ЭДО клиента {CounterpartyId}, страница {Page}: {Elapsed}",
				Entity.Id,
				pageNumber + 1,
				totalStopwatch.Elapsed);
		}

		private void UpdateEdoDocumentsPaginationControls()
		{
			ybuttonEdoDocumentsPreviousPage.Sensitive = _edoDocumentsCurrentPage > 0;
			ybuttonEdoDocumentsNextPage.Sensitive = _edoDocumentsHasNextPage;
			ylabelEdoDocumentsPage.LabelProp = $"Страница {_edoDocumentsCurrentPage + 1}";
		}

		private void RefreshBulkEmailEventStatus()
		{
			var lastBulkEmailEvent = _emailRepository.GetLastBulkEmailEvent(UoW, Entity.Id);

			if(lastBulkEmailEvent == null || lastBulkEmailEvent is SubscribingBulkEmailEvent)
			{
				ylabelBulkEmailEventDate.LabelProp = "Контрагент подписан на массовую рассылку";
				ybuttonSubscribe.Visible = false;
				ybuttonUnsubscribe.Visible = true;
				return;
			}

			ylabelBulkEmailEventDate.LabelProp = lastBulkEmailEvent.ActionTime.ToString();
			ybuttonSubscribe.Visible = true;
			ybuttonUnsubscribe.Visible = false;
		}

		private Func<IUnitOfWork, IQueryOver<CounterpartyEmail>> EmailItemsSourceQueryFunction => (uow) =>
		{
			CounterpartyEmail counterpartyEmailAlias = null;
			StoredEmail storedEmailAlias = null;
			EmailRow resultAlias = null;

			var itemsQuery = uow.Session.QueryOver(() => counterpartyEmailAlias)
				.JoinAlias(() => counterpartyEmailAlias.StoredEmail, () => storedEmailAlias)
				.Where(() => counterpartyEmailAlias.Counterparty.Id == Entity.Id);

			itemsQuery
				.SelectList(list => list
					.Select(() => storedEmailAlias.SendDate).WithAlias(() => resultAlias.Date)
					.Select(() => counterpartyEmailAlias.Type).WithAlias(() => resultAlias.Type)
					.Select(() => storedEmailAlias.Subject).WithAlias(() => resultAlias.Subject)
					.Select(() => storedEmailAlias.State).WithAlias(() => resultAlias.State)
				)
				.OrderBy(() => storedEmailAlias.SendDate).Desc
				.TransformUsing(Transformers.AliasToBean<EmailRow>());

			return itemsQuery;
		};

		public IEntityEntryViewModel SubtypeEntryViewModel { get; private set; }
		public INavigationManager NavigationManager => Startup.MainWin.NavigationManager;

		private void CheckIsChainStoreOnToggled(object sender, EventArgs e)
		{
		}

		private void OnButtonLoadFromDeliveryPointClicked(object sender, EventArgs e)
		{
			var filter = new DeliveryPointJournalFilterViewModel
			{
				Counterparty = Entity
			};
			var dpFactory = _lifetimeScope.Resolve<IDeliveryPointJournalFactory>(new TypedParameter(typeof(DeliveryPointJournalFilterViewModel), filter));
			var dpJournal = dpFactory.CreateDeliveryPointByClientJournal();
			dpJournal.SelectionMode = JournalSelectionMode.Single;
			dpJournal.OnEntitySelectedResult += OnDeliveryPointJournalEntitySelected;
			TabParent.AddSlaveTab(this, dpJournal);
		}

		private void OnDeliveryPointJournalEntitySelected(object sender, JournalSelectedNodesEventArgs e)
		{
			if(e.SelectedNodes.FirstOrDefault() is DeliveryPointByClientJournalNode node)
			{
				yentrySpecialDeliveryAddress.Text = node.CompiledAddress;
			}
		}

		public void ActivateContactsTab()
		{
			if(radioContacts.Sensitive)
			{
				radioContacts.Active = true;
			}
		}

		public void ActivateEdoTab()
		{
			if(rbnEdo.Sensitive)
			{
				rbnEdo.Active = true;
			}
		}

		public void ActivateDetailsTab()
		{
			if(radioDetails.Sensitive)
			{
				radioDetails.Active = true;
			}
		}

		private void OnAllCounterpartyOrdersActivated(object sender, EventArgs e)
		{
			NavigationManager.OpenViewModel<OrderJournalViewModel, Action<OrderJournalFilterViewModel>>(
				null,
				filter => filter.RestrictCounterparty = Entity,
				OpenPageOptions.IgnoreHash);
		}

		private void OnCounterpartyComplaintsActivated(object sender, EventArgs e)
		{
			NavigationManager.OpenViewModel<ComplaintsJournalsViewModel, Action<ComplaintFilterViewModel>>(
				null,
				filterConfig => filterConfig.Counterparty = Entity,
				OpenPageOptions.IgnoreHash);
		}

		private void OnLogisticsRequirementsSelectionChanged(object sender, PropertyChangedEventArgs e)
		{
			Entity.LogisticsRequirements = logisticsRequirementsView.ViewModel.Entity;
		}

		private bool _canClose = true;
		private bool _hasSaveFailed;

		public bool CanClose()
		{
			if(!_canClose)
			{
				MessageDialogHelper.RunInfoDialog("Дождитесь завершения сохранения и повторите");
			}

			return _canClose;
		}

		private void SetSensetivity(bool isSensetive)
		{
			_canClose = isSensetive;
			buttonSave.Sensitive = isSensetive;
			btnCancel.Sensitive = isSensetive;
		}

		public override bool Save()
		{
			if(_hasSaveFailed)
			{
				return false;
			}

			try
			{
				SetSensetivity(false);

				if(Entity.PayerSpecialKPP == string.Empty)
				{
					Entity.PayerSpecialKPP = null;
				}

				RemoveEmptyEmailsAndPhones();				

				if(!ServicesConfig.ValidationService.Validate(Entity, _validationContext))
				{
					return false;
				}

				try
				{
					_counterpartyService.StopShipmentsIfNeeded(Entity, CurrentEmployee, _cancellationTokenCheckLiquidationSource.Token).GetAwaiter().GetResult();
				}
				catch(Exception ex)
				{
					MessageDialogHelper.RunWarningDialog($"Не удалось проверить контрагента в ФНС: {ex.Message}", "Ошибка проверки статуса в ФНС");
					_logger.Warn("Не удалось проверить контрагента в ФНС: {Reason}",
					ex.Message);
				}

				_logger.Info("Сохраняем контрагента...");
				try
				{
					SaveWithPhoneArchiving();
				}
				catch(Exception ex)
				{
					_logger.Error(ex, "Ошибка сохранения карточки клиента с архивацией телефонов");
					_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Error,
						"Не удалось завершить сохранение карточки клиента. Карточка будет закрыта. "
						+ "Откройте её повторно и проверьте данные перед повторным внесением изменений.");
					return false;
				}
				_phonesViewModel.AcceptChanges();
				treeViewExternalCounterparties.SetItemsSource(_externalCounterpartyRepository.GetPersonalCounterpartyExternalUsersInfo(UoW, Entity.Id));
				SaveEmailSubscriptions();
				AddAttachedFilesIfNeeded();
				UpdateAttachedFilesIfNeeded();
				DeleteAttachedFilesIfNeeded();
				_attachedFileInformationsViewModel.ClearPersistentInformationCommand.Execute();
				_logger.Info("Ok.");
				return true;
			}
			finally
			{
				SetSensetivity(true);
				if(_hasSaveFailed)
				{
					OnCloseTab(false, CloseSource.Cancel);
				}
			}
		}

		private void SaveWithPhoneArchiving()
		{
			try
			{
				_phonesViewModel.PrepareSave();

				UoW.Save();
			}
			catch
			{
				_hasSaveFailed = true;
				UoW.Dispose();
				throw;
			}
		}

		private void SaveEmailSubscriptions()
		{
			if(_disableClosingDeliveriesMailingInitValue == Entity.DisableClosingDeliveriesMailing)
			{
				return;
			}

			using(var unitOfWork = ServicesConfig.UnitOfWorkFactory.CreateWithoutRoot("Подписка на рассылку"))
			{
				if(Entity.DisableClosingDeliveriesMailing)
				{
					UnsubscribeForDeliveriesClosingEmails(unitOfWork);
				}
				else
				{
					SubscribeForDeliveriesClosingEmails(unitOfWork);
				}

				unitOfWork.Commit();
			}
		}

		private void RemoveEmptyEmailsAndPhones()
		{
			_phonesViewModel.RemoveEmpty();
			emailsView.ViewModel.RemoveEmpty();
		}

		private void AddAttachedFilesIfNeeded()
		{
			var errors = new Dictionary<string, string>();
			var repeat = false;

			if(!_attachedFileInformationsViewModel.FilesToAddOnSave.Any())
			{
				return;
			}

			do
			{
				foreach(var fileName in _attachedFileInformationsViewModel.FilesToAddOnSave)
				{
					var result = _counterpartyFileStorageService.CreateFileAsync(Entity, fileName,
					new MemoryStream(_attachedFileInformationsViewModel.AttachedFiles[fileName]), _cancellationTokenSource.Token)
						.GetAwaiter()
						.GetResult();

					if(result.IsFailure && !result.Errors.All(x => x.Code == S3.FileAlreadyExists.ToString()))
					{
						errors.Add(fileName, string.Join(", ", result.Errors.Select(e => e.Message)));
					}
				}

				if(errors.Any())
				{
					repeat = _interactiveService.Question(
						"Не удалось загрузить файлы:\n" +
						string.Join("\n- ", errors.Select(fekv => $"{fekv.Key} - {fekv.Value}")) + "\n" +
						"\n" +
						"Повторить попытку?",
						"Ошибка загрузки файлов");

					errors.Clear();
				}
				else
				{
					repeat = false;
				}
			}
			while(repeat);
		}

		private void UpdateAttachedFilesIfNeeded()
		{
			if(!_attachedFileInformationsViewModel.FilesToUpdateOnSave.Any())
			{
				return;
			}

			foreach(var fileName in _attachedFileInformationsViewModel.FilesToUpdateOnSave)
			{
				_counterpartyFileStorageService.UpdateFileAsync(Entity, fileName, new MemoryStream(_attachedFileInformationsViewModel.AttachedFiles[fileName]), _cancellationTokenSource.Token)
					.GetAwaiter()
					.GetResult();
			}
		}

		private void DeleteAttachedFilesIfNeeded()
		{
			if(!_attachedFileInformationsViewModel.FilesToDeleteOnSave.Any())
			{
				return;
			}

			foreach(var fileName in _attachedFileInformationsViewModel.FilesToDeleteOnSave)
			{
				_counterpartyFileStorageService.DeleteFileAsync(Entity, fileName, _cancellationTokenSource.Token)
					.GetAwaiter()
					.GetResult();
			}
		}

		/// <summary>
		/// Поиск контрагентов с таким же ИНН
		/// </summary>
		/// <returns><c>true</c>, if duplicate was checked, <c>false</c> otherwise.</returns>
		private bool CheckDuplicate()
		{
			string INN = UoWGeneric.Root.INN;
			IList<Counterparty> counterarties = _counterpartyRepository.GetCounterpartiesByINN(UoW, INN);
			return counterarties != null && counterarties.Any(x => x.Id != UoWGeneric.Root.Id);
		}

		protected void OnRadioInfoToggled(object sender, EventArgs e)
		{
			if(radioInfo.Active)
			{
				notebook1.CurrentPage = 0;
			}
		}

		protected void OnRadioContactsToggled(object sender, EventArgs e)
		{
			if(radioContacts.Active)
			{
				notebook1.CurrentPage = 1;
			}
		}

		protected void OnRadioDetailsToggled(object sender, EventArgs e)
		{
			if(radioDetails.Active)
			{
				notebook1.CurrentPage = 2;
			}
		}

		protected void OnRadiobuttonProxiesToggled(object sender, EventArgs e)
		{
			if(radiobuttonProxies.Active)
			{
				notebook1.CurrentPage = 3;
			}
		}

		protected void OnRadioContractsToggled(object sender, EventArgs e)
		{
			if(radioContracts.Active)
			{
				notebook1.CurrentPage = 4;
			}
		}

		protected void OnRadioDocumentsToggled(object sender, EventArgs e)
		{
			if(!_documentsConfigured)
			{
				ConfigureTabDocuments();
				_documentsConfigured = true;
			}

			if(radioDocuments.Active)
			{
				notebook1.CurrentPage = 5;
			}
		}

		protected void OnRadioDeliveryPointToggled(object sender, EventArgs e)
		{
			if(!_deliveryPointsConfigured)
			{
				ConfigureTabDeliveryPoints();
				_deliveryPointsConfigured = true;
			}

			if(radioDeliveryPoint.Active)
			{
				notebook1.CurrentPage = 6;
			}
		}

		protected void OnRadioTagsToggled(object sender, EventArgs e)
		{
			if(radioTags.Active)
			{
				notebook1.CurrentPage = 7;
			}
		}

		protected void OnRadioSpecialDocFieldsToggled(object sender, EventArgs e)
		{
			if(radioSpecialDocFields.Active)
			{
				notebook1.CurrentPage = 8;
			}
		}

		protected void OnRbnPricesToggled(object sender, EventArgs e)
		{
			if(rbnPrices.Active)
			{
				notebook1.CurrentPage = 9;
			}
		}

		public void OpenFixedPrices()
		{
			notebook1.CurrentPage = 10;
		}

		protected void OnRadioEmailsToggled(object sender, EventArgs e)
		{
			if(rbnEmails.Active)
			{
				notebook1.CurrentPage = 11;
				ConfigureTabEmails();
			}
		}

		protected void OnRadioEdoToggled(object sender, EventArgs e)
		{
			if(rbnEdo.Active)
			{
				notebook1.CurrentPage = 12;
			}
		}

		protected void OnRadioEdoDocumentsToggled(object sender, EventArgs e)
		{
			if(rbnEdoDocuments.Active)
			{
				notebook1.CurrentPage = 13;
				if(!_edoDocumentsLoaded)
				{
					UpdateEdoDocumentDataNodes();
				}
			}
		}

		private void OnEnumCounterpartyTypeChanged(object sender, EventArgs e)
		{
			rbnPrices.Visible = Entity.CounterpartyType == CounterpartyType.Supplier;
			if(Entity.CounterpartyType == CounterpartyType.Dealer)
			{
				Entity.PersonType = PersonType.legal;
			}
		}

		private void OnEnumCounterpartyTypeChangedByUser(object sender, EventArgs e)
		{
			if(Entity.ObservableSuplierPriceItems.Any() && Entity.CounterpartyType == CounterpartyType.Buyer)
			{
				var response = MessageDialogHelper.RunWarningDialog(
					"Смена типа контрагента",
					"При смене контрагента с поставщика на покупателя произойдёт очистка списка цен на поставляемые им номенклатуры. Продолжить?",
					ButtonsType.YesNo
				);
				if(response)
				{
					Entity.ObservableSuplierPriceItems.Clear();
				}
				else
				{
					Entity.CounterpartyType = CounterpartyType.Supplier;
				}
			}
		}

		protected void OnEnumPersonTypeChanged(object sender, EventArgs e)
		{
			labelFIO.Visible = entryFIO.Visible = Entity.PersonType == PersonType.natural;
			labelShort.Visible = labelShort1.Visible = comboboxOpf.Visible = yentryOrganizationName.Visible =
				labelFullName.Visible = entryFullName.Visible =
					entryMainCounterparty.Visible = labelMainCounterparty.Visible =
						radioDetails.Visible = radiobuttonProxies.Visible = lblPaymentType.Visible =
							enumPayment.Visible = (Entity.PersonType == PersonType.legal);

			if(Entity.PersonType != PersonType.legal && Entity.TaxType != TaxType.None)
			{
				Entity.TaxType = TaxType.None;
			}

			if(Entity.PersonType == PersonType.natural)
			{
				var personFullName = GetPersonFullName();
				if(!string.IsNullOrEmpty(personFullName))
				{
					Entity.Name = personFullName;
				}
			}
		}

		protected void OnEnumPaymentEnumItemSelected(object sender, ItemSelectedEventArgs e)
		{
			enumDefaultDocumentType.Visible = labelDefaultDocumentType.Visible = (PaymentType)e.SelectedItem == PaymentType.Cashless;
		}

		protected void OnEnumPaymentChangedByUser(object sender, EventArgs e)
		{
			if(Entity.PaymentMethod == PaymentType.Cashless)
			{
				Entity.DefaultDocumentType = DefaultDocumentType.upd;
			}
			else
			{
				Entity.DefaultDocumentType = null;
			}
		}

		protected void OnYentrySignPostFocusInEvent(object o, FocusInEventArgs args)
		{
			if(!CanEdit)
			{
				return;
			}
			if(yentrySignPost.Completion == null)
			{
				yentrySignPost.Completion = new EntryCompletion();
				var list = _counterpartyRepository.GetUniqueSignatoryPosts(UoW);
				yentrySignPost.Completion.Model = ListStoreWorks.CreateFromEnumerable(list);
				yentrySignPost.Completion.TextColumn = 0;
				yentrySignPost.Completion.Complete();
			}
		}

		protected void OnYentrySignBaseOfFocusInEvent(object o, FocusInEventArgs args)
		{
			if(!CanEdit)
			{
				return;
			}
			if(yentrySignBaseOf.Completion == null)
			{
				yentrySignBaseOf.Completion = new EntryCompletion();
				var list = _counterpartyRepository.GetUniqueSignatoryBaseOf(UoW);
				yentrySignBaseOf.Completion.Model = ListStoreWorks.CreateFromEnumerable(list);
				yentrySignBaseOf.Completion.TextColumn = 0;
				yentrySignBaseOf.Completion.Complete();
			}
		}

		private void RefWin_ObjectSelected(object sender, OrmReferenceObjectSectedEventArgs e)
		{
			if(e.Subject is Tag tag)
			{
				Entity.ObservableTags.Add(tag);
			}
		}

		protected void OnButtonAddTagClicked(object sender, EventArgs e)
		{
			var refWin = new OrmReference(typeof(Tag))
			{
				Mode = OrmReferenceMode.Select
			};
			refWin.ObjectSelected += RefWin_ObjectSelected;
			TabParent.AddSlaveTab(this, refWin);
		}

		protected void OnButtonDeleteTagClicked(object sender, EventArgs e)
		{
			if(ytreeviewTags.GetSelectedObject() is Tag tag)
			{
				Entity.ObservableTags.Remove(tag);
			}
		}

		protected void OnDatalegalname1OwnershipChanged(object sender, EventArgs e)
		{
			validatedKPP.Sensitive = Entity.TypeOfOwnership != "ИП";
			var personFullName = GetPersonFullName();
			if(Entity.TypeOfOwnership == "ИП" && !string.IsNullOrEmpty(personFullName))
			{
				Entity.Name = Entity.FullName = personFullName;
			}
		}

		protected void OnChkNeedNewBottlesToggled(object sender, EventArgs e)
		{
			Entity.NewBottlesNeeded = chkNeedNewBottles.Active;
		}

		protected void OnYcheckSpecialDocumentsToggled(object sender, EventArgs e)
		{
			radioSpecialDocFields.Visible = ycheckSpecialDocuments.Active;

			UpdateOurOrganizationSpecialAccountItemList();
		}

		private void OnEntryPersonNamePartChanged(object sender, EventArgs e)
		{
			var personFullName = GetPersonFullName();
			if(!string.IsNullOrEmpty(personFullName))
			{
				Entity.Name = Entity.FullName = personFullName;
			}
		}

		private string GetPersonFullName()
		{
			StringBuilder personFullName = new StringBuilder();

			if(Entity.TypeOfOwnership == "ИП" && Entity.PersonType == PersonType.legal)
			{
				personFullName.Append("ИП ");
			}

			personFullName.Append(PersonHelper.PersonFullName(Entity.Surname, Entity.FirstName, Entity.Patronymic));

			return personFullName.ToString();
		}

		#region CloseDelivery //Переделать на PermissionCommentView

		private void SetVisibilityForCloseDeliveryComments()
		{
			labelCloseDelivery.Visible = Entity.IsDeliveriesClosed;
			GtkScrolledWindowCloseDelivery.Visible = Entity.IsDeliveriesClosed;
			ytextviewCloseComment.Buffer.Text = Entity.IsDeliveriesClosed ? Entity.CloseDeliveryComment : String.Empty;
			ytextviewCloseComment.Sensitive = false;

			if(!Entity.IsDeliveriesClosed)
			{
				return;
			}

			labelCloseDelivery.LabelProp = "<b>Поставки закрыты</b>" + Environment.NewLine +
										   "<b>Комментарий по закрытию поставок:</b>";
		}

		#endregion CloseDelivery

		protected void OnYbuttonAddNomClicked(object sender, EventArgs e)
		{
			(NavigationManager as ITdiCompatibilityNavigation).OpenViewModelOnTdi<NomenclaturesJournalViewModel>(
				this,
				OpenPageOptions.AsSlave,
				viewModel =>
				{
					viewModel.SelectionMode = JournalSelectionMode.Single;
					viewModel.OnSelectResult += Journal_OnEntitySelectedResult;
				});
		}

		private void Journal_OnEntitySelectedResult(object sender, JournalSelectedEventArgs e)
		{
			var selectedNode = e.SelectedObjects.Cast<NomenclatureJournalNode>().FirstOrDefault();
			if(selectedNode == null)
			{
				return;
			}

			if(Entity.SpecialNomenclatures.Any(x => x.Nomenclature.Id == selectedNode.Id))
			{
				return;
			}

			var selectedNomenclature = UoW.GetById<Nomenclature>(selectedNode.Id);
			var specNomenclature = new SpecialNomenclature
			{
				Nomenclature = selectedNomenclature,
				Counterparty = Entity
			};

			Entity.SpecialNomenclatures.Add(specNomenclature);
		}

		private void NomenclatureSelectDlg_ObjectSelected(object sender, OrmReferenceObjectSectedEventArgs e)
		{
			var specNom = new SpecialNomenclature
			{
				Nomenclature = e.Subject as Nomenclature,
				Counterparty = Entity
			};

			if(Entity.SpecialNomenclatures.Any(x => x.Nomenclature.Id == specNom.Nomenclature.Id))
			{
				return;
			}

			Entity.SpecialNomenclatures.Add(specNom);
		}

		protected void OnYbuttonRemoveNomClicked(object sender, EventArgs e)
		{
			Entity.SpecialNomenclatures.Remove(ytreeviewSpecialNomenclature.GetSelectedObject<SpecialNomenclature>());
		}

		protected void OnEnumcomboCargoReceiverSourceChangedByUser(object sender, EventArgs e)
		{
			UpdateCargoReceiver();
		}

		private string _cargoReceiverBackupBuffer;
		private AttachedFileInformationsViewModel _attachedFileInformationsViewModel;

		private void UpdateCargoReceiver()
		{
			if(Entity.CargoReceiverSource != CargoReceiverSource.Special)
			{
				if(Entity.CargoReceiver != _cargoReceiverBackupBuffer && !string.IsNullOrWhiteSpace(Entity.CargoReceiver))
				{
					_cargoReceiverBackupBuffer = Entity.CargoReceiver;
				}

				Entity.CargoReceiver = null;
			}
			else
			{
				Entity.CargoReceiver = _cargoReceiverBackupBuffer;
			}
		}

		protected void OnButtonUnsubscribeClicked(object sender, EventArgs e)
		{
			var unsubscribingReason = _emailRepository.GetBulkEmailEventOperatorReason(UoW, _emailSettings);

			var unsubscribingEvent = new UnsubscribingBulkEmailEvent
			{
				Reason = unsubscribingReason,
				ReasonDetail = CurrentEmployee.GetPersonNameWithInitials(),
				Counterparty = Entity
			};

			using(var unitOfWork = ServicesConfig.UnitOfWorkFactory.CreateWithoutRoot("Сохранение отписки от массовой рассылки"))
			{
				unitOfWork.Save(unsubscribingEvent);
				unitOfWork.Commit();
			}

			RefreshBulkEmailEventStatus();
		}

		protected void OnButtonSubscribeClicked(object sender, EventArgs e)
		{
			var subscribingReason = _emailRepository.GetBulkEmailEventOperatorReason(UoW, _emailSettings);

			var subscribingEvent = new SubscribingBulkEmailEvent
			{
				Reason = subscribingReason,
				ReasonDetail = CurrentEmployee.GetPersonNameWithInitials(),
				Counterparty = Entity
			};

			using(var unitOfWork = ServicesConfig.UnitOfWorkFactory.CreateWithoutRoot("Сохранение подписки на массовую рассылку"))
			{
				unitOfWork.Save(subscribingEvent);
				unitOfWork.Commit();
			}

			RefreshBulkEmailEventStatus();
		}

		protected void OnYbuttonRegistrationInChestnyZnakClicked(object sender, EventArgs e)
		{
			if(Entity.CheckForINNDuplicate(_counterpartyRepository, UoW))
			{
				_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Error,
					"Контрагент с данным ИНН уже существует.\nПроверка в Честном знаке не выполнена.");

				return;
			}

			var statusResult =
				_clientsTrueMarkRegistration.GetTrueMarkRegistrationStatus(Entity.INN, _cancellationTokenSource.Token).GetAwaiter().GetResult();

			if(statusResult.IsFailure)
			{
				var error = statusResult.Errors.FirstOrDefault();
				_commonServices.InteractiveService.ShowMessage(
					ImportanceLevel.Error,
					error?.Message ?? "Ошибка при проверке статуса регистрации клиента в ЧЗ");
				return;
			}

			var registrationInfo = statusResult.Value;

			Entity.RegistrationInChestnyZnakStatus = registrationInfo.Status;
			Entity.UpdateRegisteredTrueMarkProductGroups(registrationInfo.ProductGroups);

			_counterpartyEdoAccountsViewModel.RefreshEdoLightsMatrices();

			_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Info,
				$"Статус регистрации в Честном Знаке:\n\"{registrationInfo.Status.GetEnumDisplayName()}\"\n" +
				$"Товарные группы: {registrationInfo.ProductGroupsDisplay}");
		}

		public override void Dispose()
		{
			_cancellationTokenSource.Cancel();
			base.Dispose();
		}

		protected void OnButtonRequestByInnClicked(object sender, EventArgs e)
		{
			var dadataRequestDto = new DadataRequestDto
			{
				Inn = Entity.INN
			};

			OpenRevenueServicePage(dadataRequestDto);
		}

		protected void OnButtonCopyAccountDetailsClicked(object sender, EventArgs e)
		{
			var accountData = $"ИНН: {Entity.INN}\n" +
				$"КПП: {Entity.KPP}\n" +
				$"ЮР. адрес: {Entity.RawJurAddress}\n" +
				$"ФИО: {Entity.SignatoryFIO}\n" +
				$"В лице: {Entity.SignatoryPost}\n" +
				$"На основании:  {Entity.SignatoryBaseOf}";

			GetClipboard(Selection.Clipboard).Text = accountData;
		}

		protected void OnButtonRequestByInnAndKppClicked(object sender, EventArgs e)
		{
			var dadataRequestDto = new DadataRequestDto
			{
				Inn = Entity.INN,
				Kpp = Entity.KPP
			};

			OpenRevenueServicePage(dadataRequestDto);
		}

		private void OpenRevenueServicePage(DadataRequestDto dadataRequestDto)
		{
			var revenueServicePage = NavigationManager.OpenViewModel<CounterpartyDetailsFromRevenueServiceViewModel, DadataRequestDto,
				IRevenueServiceClient, CancellationToken>(null, dadataRequestDto, _revenueServiceClient, _cancellationTokenSource.Token);

			revenueServicePage.ViewModel.OnSelectResult += (o, a) =>
			{
				if(a.IsActive
				   || _commonServices.InteractiveService.Question("Вы действительно хотите подгрузить недействующие реквизиты?"))
				{
					FillEntityDetailsFromRevenueService(a);
				}

				Entity.RevenueStatus = a.State.ConvertToRevenueStatus();
				Entity.RevenueStatusDate = a.StateDate;

				_counterpartyService.StopShipmentsIfNeeded(Entity, CurrentEmployee);
			};
		}

		private void FillEntityDetailsFromRevenueService(CounterpartyRevenueServiceDto revenueServiceRow)
		{
			Entity.KPP = revenueServiceRow.Kpp;
			Entity.Name = revenueServiceRow.ShortName ?? revenueServiceRow.FullName;
			Entity.FullName = revenueServiceRow.FullName ?? Entity.Name;
			Entity.RawJurAddress = revenueServiceRow.Address;

			if((revenueServiceRow.Opf ?? string.Empty).Length > 0 && (revenueServiceRow.OpfFull ?? string.Empty).Length > 0)
			{
				Entity.TypeOfOwnership = revenueServiceRow.Opf;

				Entity.Name = $"{revenueServiceRow.Opf} {Entity.Name}";
				Entity.FullName = $"{revenueServiceRow.Opf} {Entity.FullName}";

				if(!GetAllComboboxOpfValues().Any(t => t == revenueServiceRow.Opf))
				{
					AddNewOrganizationOwnershipType(revenueServiceRow.Opf, revenueServiceRow.OpfFull);
				}
				SetActiveComboboxOpfValue(Entity.TypeOfOwnership);
			}

			if(revenueServiceRow.Opf == "ИП")
			{
				Entity.SignatoryFIO = string.Empty;

				Entity.Surname = revenueServiceRow.PersonSurname ?? string.Empty;
				Entity.FirstName = revenueServiceRow.PersonName ?? string.Empty;
				Entity.Patronymic = revenueServiceRow.PersonPatronymic ?? string.Empty;
			}
			else
			{
				Entity.SignatoryFIO = revenueServiceRow.TitlePersonFullName;

				Entity.Surname = string.Empty;
				Entity.FirstName = string.Empty;
				Entity.Patronymic = string.Empty;
			}

			if(revenueServiceRow.Phones != null)
			{
				var phonesToAdd = revenueServiceRow.Phones
					.Where(number => !Entity.Phones.Any(x => x.Number == number));

				foreach(var number in phonesToAdd)
				{
					_phonesViewModel.PhonesList.Add(new Phone
					{
						Counterparty = Entity,
						Number = number
					});
				}
			}

			if(revenueServiceRow.Emails != null)
			{
				var emailsToAdd = revenueServiceRow.Emails
					.Where(email => Entity.Emails.All(x => x.Address != email));

				foreach(var email in emailsToAdd)
				{
					emailsView.ViewModel.EmailsList.Add(new Email
					{
						Counterparty = Entity,
						Address = email
					});
				}
			}
		}

		private void AddNewOrganizationOwnershipType(string abbreviation, string fullName)
		{
			if(!GetAllOrganizationOwnershipTypes().Any(t => t.Abbreviation == abbreviation))
			{
				var newOrganizationOwnershipType = new OrganizationOwnershipType()
				{
					Abbreviation = abbreviation,
					FullName = fullName,
					IsArchive = false
				};

				using(var uowOrganization = ServicesConfig.UnitOfWorkFactory.CreateWithNewRoot(newOrganizationOwnershipType))
				{
					uowOrganization.Save(newOrganizationOwnershipType);
				}
			}
			FillComboboxOpf();
		}

		private List<OrganizationOwnershipType> GetAllOrganizationOwnershipTypes()
		{
			return _organizationRepository
				.GetAllOrganizationOwnershipTypes(UoW)
				.OrderBy(t => t.Id)
				.ToList();
		}

		private List<string> GetAvailableOrganizationOwnershipTypes()
		{
			return GetAllOrganizationOwnershipTypes()
					.Where(t => !t.IsArchive || (Entity.TypeOfOwnership != null && t.Abbreviation == Entity.TypeOfOwnership))
					.Select(t => t.Abbreviation)
					.ToList<string>();
		}

		private void ComboboxOpfChanged(object sender, EventArgs e)
		{
			Entity.TypeOfOwnership = comboboxOpf.ActiveText;
		}

		private void FillComboboxOpf()
		{
			var availableOrganizationOwnershipTypes = GetAvailableOrganizationOwnershipTypes();
			var currentOwnershipType = Entity.TypeOfOwnership;

			while(GetAllComboboxOpfValues().Count() > 0)
			{
				comboboxOpf.RemoveText(0);
			}

			comboboxOpf.AppendText("");

			foreach(var ownershipType in availableOrganizationOwnershipTypes)
			{
				comboboxOpf.AppendText(ownershipType);
			}

			Entity.TypeOfOwnership = SetActiveComboboxOpfValue(currentOwnershipType) ? currentOwnershipType : String.Empty;
		}

		private List<string> GetAllComboboxOpfValues()
		{
			List<string> values = new List<string>();
			TreeIter iter;
			comboboxOpf.Model.GetIterFirst(out iter);
			do
			{
				Value thisRow = new Value();
				comboboxOpf.Model.GetValue(iter, 0, ref thisRow);
				if(((thisRow.Val as string) ?? String.Empty).Length > 0)
				{
					values.Add(thisRow.Val as string);
				}
			} while(comboboxOpf.Model.IterNext(ref iter));

			return values;
		}

		private bool SetActiveComboboxOpfValue(string value)
		{
			if(string.IsNullOrEmpty(value))
			{
				return false;
			}

			TreeIter iter;
			comboboxOpf.Model.GetIterFirst(out iter);
			do
			{
				Value thisRow = new Value();
				comboboxOpf.Model.GetValue(iter, 0, ref thisRow);
				if(((thisRow.Val as string) ?? String.Empty) == value)
				{
					comboboxOpf.SetActiveIter(iter);
					return true;
				}
			} while(comboboxOpf.Model.IterNext(ref iter));

			return false;
		}

		private void OnEnumPersonTypeChangedByUser(object sender, EventArgs e)
		{
			emailsView.ViewModel.UpdatePersonType(Entity.PersonType);
		}

		private Bank FillBank(NewCounterpartyParameters parameters)
		{
			var bank = BankRepository.GetBankByBik(UoW, parameters.CounterpartyBik);

			if(bank == null)
			{
				bank = new Bank
				{
					Bik = parameters.CounterpartyBik,
					Name = parameters.CounterpartyBank
				};
				var corAcc = new CorAccount { CorAccountNumber = parameters.CounterpartyCorrespondentAcc };
				bank.CorAccounts.Add(corAcc);
				bank.DefaultCorAccount = corAcc;
				UoW.Save(bank);
			}

			return bank;
		}

		private void UnsubscribeForDeliveriesClosingEmails(IUnitOfWork unitOfWork)
		{
			var unsubscribingReason = _emailRepository.GetBulkEmailEventOperatorReason(UoW, _emailSettings);

			var unsubscribingEvent = new UnsubscribingBulkEmailEvent
			{
				Reason = unsubscribingReason,
				ReasonDetail = CurrentEmployee.GetPersonNameWithInitials(),
				Counterparty = Entity,
				CounterpartyEmailType = CounterpartyEmailType.ClosingDeliveries
			};

			unitOfWork.Save(unsubscribingEvent);
		}

		private void SubscribeForDeliveriesClosingEmails(IUnitOfWork unitOfWork)
		{
			var subscribingReason = _emailRepository.GetBulkEmailEventOperatorReason(UoW, _emailSettings);

			var subscribingEvent = new SubscribingBulkEmailEvent
			{
				Reason = subscribingReason,
				ReasonDetail = CurrentEmployee.GetPersonNameWithInitials(),
				Counterparty = Entity,
				CounterpartyEmailType = CounterpartyEmailType.ClosingDeliveries
			};

			unitOfWork.Save(subscribingEvent);
		}

		#region ResendEdoDocuments

		public EdoDockflowData SelectedEdoDockflowData
		{
			get => _selectedEdoDockflowData;
			set
			{
				if(value == _selectedEdoDockflowData)
				{
					return;
				}

				_selectedEdoDockflowData = value;

				_edoInOrderDocumentActionsViewModel.SelectedDocument = BuildHistoryRowOrNull(value);
			}
		}

		private void OnYButtonEdoDocumentsSendAllUnsentClicked(object sender, EventArgs e)
		{
			var newRequests = new List<PrimaryEdoRequest>();
			var blockedByClosedPeriodCount = 0;
			using(var resendUow = _unitOfWorkFactory.CreateWithoutRoot("Переотправка документов ЭДО клиента"))
			{
				var documentEdoTasks =
					_edoDocflowRepository.GetClientSavedToPoolDocumentTaskIdsForResend(resendUow, Entity.Id, _orderRepository.GetUndeliveryStatuses())
					.Cast<OrderEdoTask>();

				var receiptEdoTasks =
					_edoDocflowRepository.GetClientSavedToPoolReceiptTaskIdsForResend(resendUow, Entity.Id, _orderRepository.GetUndeliveryStatuses())
					.Cast<OrderEdoTask>();

				var edoTasks = documentEdoTasks.Concat(receiptEdoTasks).ToList();

				var ordersWithoutRequestsIds =
					_edoDocflowRepository.GetClientOrdersWithoutEdoRequestsForUpdResend(resendUow, Entity.Id).ToList();

				var blockedOrderIds = GetClosedPeriodBlockedOrderIds(resendUow, edoTasks, ordersWithoutRequestsIds);
				blockedByClosedPeriodCount = blockedOrderIds.Count;

				var newUpdRequests = edoTasks
					.Select(task => task.FormalEdoRequest.Order.Id)
					.Where(orderId => !blockedOrderIds.Contains(orderId))
					.Select(orderId => new PrimaryEdoRequest
					{
						Order = new OrderEntity
						{
							Id = orderId
						},
						Time = DateTime.Now,
						Source = EdoRequestSource.Manual,
						DocumentType = EdoDocumentType.UPD
					});

				foreach (var newRequest in newUpdRequests)
				{
					resendUow.Save(newRequest);
					newRequests.Add(newRequest);
				}

				foreach(var orderId in ordersWithoutRequestsIds.Where(orderId => !blockedOrderIds.Contains(orderId)))
				{
					var newRequest = new PrimaryEdoRequest
					{
						Order = new OrderEntity
						{
							Id = orderId
						},
						Time = DateTime.Now,
						Source = EdoRequestSource.Manual,
						DocumentType = EdoDocumentType.UPD
					};

					resendUow.Save(newRequest);
					newRequests.Add(newRequest);
				}

				foreach(var newRequest in newRequests)
				{
					_edoRequestCreatedEventPublisher.Publish(
							resendUow,
							newRequest.Id,
							"Переотправка ушедших на сохранение кодов задач")
						.GetAwaiter()
						.GetResult();
				}

				resendUow.Commit();
			}

			UpdateEdoDocumentDataNodes(_edoDocumentsCurrentPage);

			if(blockedByClosedPeriodCount > 0)
			{
				_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Error,
					$"Не удалось переотправить документы в количестве {blockedByClosedPeriodCount}.\nПричина:\n"
					+ "Документы в закрытом бухгалтерском периоде. Для переотправки обратитесь в бухгалтерию");
			}
			else
			{
				_commonServices.InteractiveService.ShowMessage(ImportanceLevel.Info, "Переотправка выполнена.");
			}
		}

		private HashSet<int> GetClosedPeriodBlockedOrderIds(
			IUnitOfWork uow,
			List<OrderEdoTask> edoTasks,
			List<int> ordersWithoutRequestsIds)
		{
			if(_commonServices.CurrentPermissionService.ValidatePresetPermission(
				BookkeeppingPermissions.CanSendEdoDocumentsForPreviousPeriods))
			{
				return new HashSet<int>();
			}

			var closedPeriodRule = _lifetimeScope.Resolve<CanProcessOrSendEdoByClosingAccountingDate>();

			var orderIds = edoTasks
				.Select(task => task.FormalEdoRequest.Order.Id)
				.Concat(ordersWithoutRequestsIds)
				.Distinct()
				.ToList();

			if(orderIds.Count == 0)
			{
				return new HashSet<int>();
			}

			try
			{
				return new HashSet<int>(uow.GetAll<OrderEntity>()
					.Where(o => orderIds.Contains(o.Id))
					.ToList()
					.Where(o => !closedPeriodRule.Check(o.DeliveryDate))
					.Select(o => o.Id));
			}
			catch(System.Exception ex) when (ex is InvalidOperationException || ex is SettingException)
			{
				return new HashSet<int>();
			}
		}

		private EdoInOrderDocumentHistoryRowViewModel BuildHistoryRowOrNull(EdoDockflowData dockflowData)
		{
			if(dockflowData?.TaskId == null || dockflowData.TaskType == null)
			{
				return null;
			}

			var node = new EdoInOrderDocumentNode
			{
				TaskId = dockflowData.TaskId.Value,
				TaskType = dockflowData.TaskType.Value,
				TaskStatus = dockflowData.EdoTaskStatus ?? EdoTaskStatus.InProgress,
				TaskUpdStage = dockflowData.TaskUpdStage,
				TaskReceiptStage = dockflowData.TaskReceiptStage,
				TaskTenderStage = dockflowData.TaskTenderStage,
				InformalOrderDocumentType = dockflowData.OrderDocumentType,
				EdoDocumentStatus = dockflowData.EdoDocumentStatus,
				CancellationReason = dockflowData.CancellationReason,
				RequestTime = dockflowData.EdoRequestCreationTime ?? dockflowData.TaxcomDocflowCreationTime ?? default,
				RequestSource = EdoRequestSource.Manual
			};

			try
			{
				return new EdoInOrderDocumentHistoryRowViewModel(node);
			}
			catch
			{
				return null;
			}
		}

		#endregion ResendEdoDocuments

		public override void Destroy()
		{
			ybuttonEdoDocumentsSendAllUnsent.Clicked -= OnYButtonEdoDocumentsSendAllUnsentClicked;

			if(_lifetimeScope != null)
			{
				_lifetimeScope.Dispose();
				_lifetimeScope = null;
			}
			base.Destroy();
		}
	}

	public class SalesChannelSelectableNode : PropertyChangedBase
	{
		private int _id;

		public virtual int Id
		{
			get => _id;
			set => SetField(ref _id, value);
		}

		private bool _selected;

		public virtual bool Selected
		{
			get => _selected;
			set => SetField(ref _selected, value);
		}

		private string _name;

		public virtual string Name
		{
			get => _name;
			set => SetField(ref _name, value);
		}

		public string Title => Name;

		public SalesChannelSelectableNode()
		{
		}

		public SalesChannelSelectableNode(SalesChannel salesChannel)
		{
			Id = salesChannel.Id;
			Name = salesChannel.Name;
		}
	}

	public class EmailRow
	{
		public DateTime Date { get; set; }
		public CounterpartyEmailType Type { get; set; }
		public string Subject { get; set; }
		public StoredEmailStates State { get; set; }
	}
}
