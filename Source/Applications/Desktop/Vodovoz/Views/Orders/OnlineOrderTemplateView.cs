using System;
using System.Globalization;
using System.Linq;
using Autofac;
using Gamma.ColumnConfig;
using Gamma.GtkWidgets;
using Gamma.GtkWidgets.Cells;
using Gdk;
using Gtk;
using QS.Utilities;
using QS.ViewModels.Control.EEVM;
using QS.Views.GtkUI;
using QS.Widgets;
using Vodovoz.Core.Domain.Goods;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Orders;
using Vodovoz.Infrastructure;
using Vodovoz.Infrastructure.Converters;
using Vodovoz.JournalViewModels;
using Vodovoz.Presentation.ViewModels.PaymentTypes;
using Vodovoz.ViewModels.ViewModels.Orders;
using VodovozBusiness.Domain.Orders;
using VodovozBusiness.Domain.Sale;

namespace Vodovoz.Views.Orders
{
	[System.ComponentModel.ToolboxItem(true)]
	public partial class OnlineOrderTemplateView : TabViewBase<OnlineOrderTemplateViewModel>
	{
		private static readonly Color _colorPrimaryText = GdkColors.PrimaryText;
		private static readonly Color _colorBlue = GdkColors.InfoText;
		private static readonly Color _colorGreen = GdkColors.SuccessText;
		
		public OnlineOrderTemplateView(OnlineOrderTemplateViewModel viewModel) : base(viewModel)
		{
			Build();
			Configure();
		}

		private void Configure()
		{
			ConfigureMainButtons();

			ynotebook1.ShowTabs = false;
			ynotebook1.Binding
				.AddBinding(ViewModel, vm => vm.CurrentPage, w => w.CurrentPage)
				.InitializeFromSource();

			ConfigureInformationTab();
			ConfigureGoodsTab();
		}

		private void ConfigureMainButtons()
		{
			btnSave.BindCommand(ViewModel.SaveCommand);
			btnCancel.BindCommand(ViewModel.CancelCommand);

			ConfigureTemplateManageButtons();
			
			radioInformation.Binding
				.AddBinding(ViewModel, vm => vm.IsInformationTabActivated, w => w.Active)
				.InitializeFromSource();
			
			radioGoods.Binding
				.AddBinding(ViewModel, vm => vm.IsGoodsTabActivated, w => w.Active)
				.InitializeFromSource();
		}

		private void ConfigureTemplateManageButtons()
		{
			var pauseButton = new yButton();
			pauseButton.Label = "Остановить";
			pauseButton.Show();
			hboxManageBtns.Add(pauseButton);
			DontExpandManageButton(pauseButton);
			
			pauseButton.BindCommand(ViewModel.PauseCommand);
			pauseButton.Binding
				.AddBinding(ViewModel, vm => vm.CanPause, w => w.Visible)
				.InitializeFromSource();
			
			var resumeButton = new yButton();
			resumeButton.Label = "Возобновить";
			resumeButton.Show();
			hboxManageBtns.Add(resumeButton);
			DontExpandManageButton(resumeButton);
			
			resumeButton.BindCommand(ViewModel.ResumeCommand);
			resumeButton.Binding
				.AddBinding(ViewModel, vm => vm.CanResume, w => w.Visible)
				.InitializeFromSource();
			
			var archiveButton = new yButton();
			archiveButton.Label = "Архивировать";
			archiveButton.Show();
			hboxManageBtns.Add(archiveButton);
			DontExpandManageButton(archiveButton);
			
			archiveButton.BindCommand(ViewModel.ArchiveCommand);
			archiveButton.Binding
				.AddBinding(ViewModel, vm => vm.CanArchive, w => w.Visible)
				.InitializeFromSource();
		}

		private void DontExpandManageButton(Widget button)
		{
			var box = (Box.BoxChild)hboxManageBtns[button];
			box.Expand = false;
			box.Fill = false;
		}

		private void ConfigureInformationTab()
		{
			btnChangePaymentType.Clicked += BtnChangePaymentTypeOnClicked;
			
			lblStatus.Binding
				.AddBinding(ViewModel, vm => vm.StatusText, w => w.LabelProp)
				.InitializeFromSource();

			counterpartyEntry.ViewModel = ConfigureCounterpartyEntryViewModel();
			deliveryPointEntry.ViewModel = ViewModel.DeliveryPointEntryViewModel;
			
			lblCreatedTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowCreatedField, w => w.Visible)
				.InitializeFromSource();

			lblCreated.Binding
				.AddBinding(ViewModel, vm => vm.CreatedText, w => w.LabelProp)
				.AddBinding(ViewModel, vm => vm.CanShowCreatedField, w => w.Visible)
				.InitializeFromSource();
			
			lblAuthor.Binding
				.AddBinding(ViewModel, vm => vm.AuthorName, w => w.LabelProp)
				.InitializeFromSource();

			ycheckSelfDelivery.Visible = false;

			specialListCmbSelfDeliveryGeoGroup.ItemsList = ViewModel.GeoGroups;
			specialListCmbSelfDeliveryGeoGroup.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelfDeliveryGeoGroup, w => w.SelectedItem)
				.AddBinding(vm => vm.IsSelfDelivery, w => w.Visible)
				.InitializeFromSource();
			
			lblPaymentType.Binding
				.AddBinding(ViewModel, vm => vm.PaymentTypeString, w => w.LabelProp)
				.InitializeFromSource();

			enumCmbRepeatOnlineOrder.ItemsEnum = typeof(TemplateDeliveryScheduleType);
			enumCmbRepeatOnlineOrder.ShowSpecialStateNot = false;
			enumCmbRepeatOnlineOrder.Binding
				.AddBinding(ViewModel, vm => vm.DeliveryScheduleType, w => w.SelectedItem)
				.InitializeFromSource();

			deliveryScheduleEntry.ViewModel = ViewModel.DeliveryScheduleEntryViewModel;

			lblOriginalOnlineOrder.LabelProp = ViewModel.SourceOnlineOrderIdText;
			lblOriginalOnlineOrder.Selectable = true;
			
			ConfigureWeeklyWidgets();
			ConfigureMonthlyWidgets();
			
			speciallistcomboboxCallBeforeArrivalMinutes.ShowSpecialStateNot = true;
			speciallistcomboboxCallBeforeArrivalMinutes.NameForSpecialStateNot = "Не нужен";
			speciallistcomboboxCallBeforeArrivalMinutes.ItemsList = CallBeforeArrivalMinutesGenerator.Default();

			speciallistcomboboxCallBeforeArrivalMinutes.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CallBeforeArrivalMinutes, w => w.SelectedItem)
				.AddBinding(vm => vm.CanEdit, w => w.Sensitive)
				.InitializeFromSource();

			lblLastOnlineOrderTitle.Binding
				.AddFuncBinding(ViewModel, vm => !vm.IsNewEntity, w => w.Visible)
				.InitializeFromSource();

			lblLastOnlineOrder.LabelProp = ViewModel.LastOnlineOrderIdText;
			lblLastOnlineOrder.Selectable = true;
			lblLastOnlineOrder.Binding
				.AddFuncBinding(ViewModel, vm => !vm.IsNewEntity, w => w.Visible)
				.InitializeFromSource();

			evmeContactPhone.ViewModel = ViewModel.ContactPhoneEntryViewModel;

			lblLogisticRequirements.Visible = false;
			logisticsRequirementsView.ViewModel = ViewModel.LogisticsRequirementsViewModel;
			logisticsRequirementsView.Visible = false;

			textViewComment.Editable = ViewModel.CanEditOnlyFromNew;
			textViewComment.Binding
				.AddSource(ViewModel)
				.AddBinding( vm => vm.Comment, w => w.Buffer.Text)
				.InitializeFromSource();
		}

		private void BtnChangePaymentTypeOnClicked(object sender, EventArgs e)
		{
			ViewModel.NavigationManager.OpenViewModel<SelectPaymentTypeViewModel>(ViewModel, addingRegistrations: containerBuilder =>
			{
				containerBuilder.Register((cb) => ViewModel.SelectPaymentTypeViewModel);
			});
		}

		private void ConfigureWeeklyWidgets()
		{
			lblWeekDayTitle.Binding
				.AddBinding(ViewModel, vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();
			
			enumCmbWeekDay.ItemsEnum = typeof(WeekDayName);
			enumCmbWeekDay.HiddenItems = new object[] { WeekDayName.Today };
			enumCmbWeekDay.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelectedWeekday, w => w.SelectedItemOrNull)
				.AddBinding(vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();
			
			lblFirstDeliveryDateTitle.Binding
				.AddBinding(ViewModel, vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();
			
			lblRepeatEveryWeeksTitle.Binding
				.AddBinding(ViewModel, vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();

			specialCmbRepeatEveryWeeks.ItemsList = ViewModel.RepeatEveryWeeksList;
			specialCmbRepeatEveryWeeks.ShowSpecialStateNot = true;
			specialCmbRepeatEveryWeeks.SetRenderTextFunc<(int RepeatEveryWeeks, string RepeatEveryWeeksText)>(x => x.RepeatEveryWeeksText);
			specialCmbRepeatEveryWeeks.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelectedRepeatEveryWeeks, w => w.SelectedItem)
				.AddBinding(vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();

			FirstDeliveryDatePicker.IsEditable = ViewModel.CanEdit;
			FirstDeliveryDatePicker.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.FirstDeliveryDate, w => w.DateOrNull)
				.AddBinding(vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();
		}

		private void ConfigureMonthlyWidgets()
		{
			lblDayOfMonthTitle.Binding
				.AddBinding(ViewModel, vm => vm.IsMonthlySchedule, w => w.Visible)
				.InitializeFromSource();
			
			spinDayOfMonth.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelectedDayOfMonth, w => w.ValueAsInt, new ZeroToNullableIntConverter())
				.AddBinding(vm => vm.IsMonthlySchedule, w => w.Visible)
				.InitializeFromSource();
		}

		private IEntityEntryViewModel ConfigureCounterpartyEntryViewModel()
		{
			var builder = new LegacyEEVMBuilderFactory<OnlineOrderTemplateViewModel>(
				ViewModel,
				ViewModel,
				ViewModel.UoW,
				ViewModel.NavigationManager,
				ViewModel.LifetimeScope);

			var viewModel = builder.ForProperty(x => x.Counterparty)
				.UseTdiEntityDialog()
				.UseViewModelJournal<CounterpartyJournalViewModel>()
				.Finish();

			viewModel.IsEditable = ViewModel.CanEditOnlyFromNew;
			viewModel.CanViewEntity = false;

			return viewModel;
		}

		private void ConfigureGoodsTab()
		{
			ConfigureSaleItemsWidgets();
			ConfigurePromoSetsWidgets();
			ConfigureFreeRentPackagesWidgets();
			
			saleItemsDiscountReasonsView.ViewModel = ViewModel.SaleItemsDiscountReasonsViewModel;
			promoSetsDiscountReasonsView.ViewModel = ViewModel.PromoSetsDiscountReasonsViewModel;
			freeRentPackagesDiscountReasonsView.ViewModel = ViewModel.FreeRentPackagesDiscountReasonsViewModel;
			freeRentPackagesDiscountReasonsView.Visible = false;
			
			entryBottlesToReturn.Binding
				.AddBinding(ViewModel, vm => vm.BottlesReturn, w => w.Text, new NullableIntToStringConverter())
				.InitializeFromSource();
			
			lblOrderCashSum.Binding
				.AddBinding(ViewModel, vm => vm.TemplateCashSumText, w => w.LabelProp)
				.InitializeFromSource();
			
			lblTotalSum.Binding
				.AddBinding(ViewModel, vm => vm.TemplateSumText, w => w.LabelProp)
				.InitializeFromSource();
			
			entryTrifle.ValidationMode = ValidationType.Numeric;
			entryTrifle.Binding
				.AddBinding(ViewModel, vm => vm.Trifle, w => w.Text, new NullableIntToStringConverter())
				.InitializeFromSource();
		}

		private void ConfigureSaleItemsWidgets()
		{
			ConfigureTreeSaleItems();
			saleItemsExpander.Expanded = ViewModel.CanExpandSaleItems;

			btnAddGoods.BindCommand(ViewModel.AddForSaleCommand);
			btnAddMaster.BindCommand(ViewModel.AddMasterItemCommand);

			btnSaleItemRemove.BindCommand(
				ViewModel.RemoveSaleItemCommand,
				() => treeViewSaleItems.GetSelectedObjects<OnlineOrderTemplateSaleItem>());
		}

		private void ConfigureTreeSaleItems()
		{
			var config = FluentColumnsConfig<OnlineOrderTemplateSaleItem>
				.Create()
				.AddColumn("№")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => ViewModel.SaleItems.IndexOf(node) + 1)
					.XAlign(0.5f)
				.AddColumn("Наименование")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.NomenclatureString)
					.XAlign(0.5f)
				.AddColumn("Кол-во")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Count, OnItemCountEdited)
					.XAlign(0.5f)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.AddSetter((cell, node) => cell.Digits = node.Nomenclature.Unit == null ? 0 : (uint)node.Nomenclature.Unit.Digits)
					.AddSetter((cell, node) =>
					{
						cell.Editable = ViewModel.CanEditCountSaleItem
							&& node.Nomenclature.Id != ViewModel.PaidDeliveryNomenclatureId
							&& node.Nomenclature.Id != ViewModel.FastDeliveryNomenclatureId;
					}).WidthChars(10)
				.AddColumn("Цена")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => CurrencyWorks.GetShortCurrencyString(node.CalculatedPrice))
					.XAlign(0.5f)
					.AddSetter((cell, node) =>
					{
						if(ViewModel.Entity.Status == OnlineOrderTemplateStatus.Active)
						{
							cell.ForegroundGdk = _colorPrimaryText;
							if(node.IsFixedPrice)
							{
								cell.ForegroundGdk = _colorGreen;
							}
							else if(node.IsUserPrice
								&& NomenclatureEntity.GetCategoriesWithEditablePrice()
									.Contains(node.Nomenclature.Category))
							{
								cell.ForegroundGdk = _colorBlue;
							}
						}
					})
				.AddColumn("Сохр. цена")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Price)
					.WidthChars(12)
					.XAlign(0.5f)
					.Digits(2)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Editing(true)
					.AddSetter((c, node) => c.Editable = node.CanEditPrice)
					.EditedEvent(OnItemSavedPriceEdited)
					.AddSetter((cell, node) =>
					{
						if(ViewModel.Entity.Status == OnlineOrderTemplateStatus.Active)
						{
							cell.ForegroundGdk = _colorPrimaryText;
							if(node.IsFixedPrice)
							{
								cell.ForegroundGdk = _colorGreen;
							}
							else if(node.IsUserPrice
									&& NomenclatureEntity.GetCategoriesWithEditablePrice()
										.Contains(node.Nomenclature.Category))
							{
								cell.ForegroundGdk = _colorBlue;
							}
						}
					})
					.AddSetter((cell, node) =>
					{
						cell.CellBackgroundGdk = node.Status == OnlineOrderTemplateItemStatus.PriceChanged
							? GdkColors.DangerBase
							: GdkColors.PrimaryBase;
					})
					.AddTextRenderer(node => CurrencyWorks.CurrencyShortName, false)
				.AddColumn("Скидка")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.Id == 0 ? "-" : $"{node.GetCalculatedDiscount:N2}")
					.XAlign(0.5f)
					.WidthChars(10)
					.AddTextRenderer(n =>
						n.Id == 0
							? string.Empty
							: n.CalculatedIsDiscountInMoney
								? CurrencyWorks.CurrencyShortName
								: "%",
						false)
				.AddColumn("Сохр.\nскидка")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.GetSavedDiscount, OnItemSavedDiscountEdited)
					.XAlign(0.5f)
					.AddSetter((c, n) => c.Editable = true/*_canChangeDiscountValue*/)
					.AddSetter(
						(c, n) => c.Adjustment = n.IsDiscountInMoney
							? new Adjustment(0, 0, (double)(n.Price * n.Count), 1, 100, 1)
							: new Adjustment(0, 0, 100, 1, 100, 1)
					)
					.Digits(2)
					.WidthChars(10)
					.AddTextRenderer(n => n.IsDiscountInMoney
							? CurrencyWorks.CurrencyShortName
							: "%",
						false)
				.AddColumn("Скидка \nв рублях?")
					.HeaderAlignment(0.5f)
					.AddToggleRenderer(x => x.IsDiscountInMoney)
					.AddSetter((c, n) => c.Activatable = true/*_canChangeDiscountValue*/)
				.AddColumn("Основания скидок")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(x => x.DiscountReasonsNames)
					.XAlign(0.5f)
					.WrapMode(Pango.WrapMode.Word)
					.WrapWidth(350)
				.AddColumn("Сумма")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.Id == 0
						? "-"
						: CurrencyWorks.GetShortCurrencyString(node.CalculatedSum))
					.XAlign(0.5f)
				.AddColumn("Сохр.\nсумма")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => CurrencyWorks.GetShortCurrencyString(node.Sum))
					.XAlign(0.5f)
				.AddColumn("Статус")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.StatusText)
					.XAlign(0.5f)
					.WrapMode(Pango.WrapMode.Word)
					.WrapWidth(350)
					.AddSetter((cell, node) =>
					{
						cell.ForegroundGdk = node.Status != OnlineOrderTemplateItemStatus.Ok
							? GdkColors.DangerBase
							: _colorGreen;
					})
				.AddColumn("")
				;

			treeViewSaleItems.ColumnsConfig = config.Finish();
			treeViewSaleItems.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelectedSaleItem, w => w.SelectedRow)
				.AddBinding(vm => vm.SaleItems, w => w.ItemsDataSource)
				.InitializeFromSource();
		}

		private void ConfigurePromoSetsWidgets()
		{
			ConfigureTreePromoSets();
			promoSetsExpander.Expanded = ViewModel.CanExpandPromoSets;
			
			btnPromoSetAdd.BindCommand(ViewModel.AddPromoSetCommand);
			btnPromoSetRemove.BindCommand(
				ViewModel.RemovePromoSetCommand,
				() => treeViewPromoSets.GetSelectedObjects<OnlineOrderTemplatePromoSet>());
		}

		private void ConfigureTreePromoSets()
		{
			var config = FluentColumnsConfig<OnlineOrderTemplatePromoSet>
				.Create()
				.AddColumn("№")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => ViewModel.PromoSets.IndexOf(node) + 1)
					.XAlign(0.5f)
				.AddColumn("Наименование")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.PromoSetName)
					.XAlign(0.5f)
				.AddColumn("Кол-во")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Count, OnItemCountEdited)
					.Editing(ViewModel.CanEditCountPromoSet)
					.XAlign(0.5f)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Digits(0)
					.WidthChars(10)
				.AddColumn("Цена")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => CurrencyWorks.GetShortCurrencyString(node.CalculatedPrice))
					.XAlign(0.5f)
				.AddColumn("Сохр. цена")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Price)
					.WidthChars(12)
					.XAlign(0.5f)
					.Digits(2)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0)).Editing(true)
					.AddSetter((c, node) => c.Editable = node.CanEditPrice)
					.EditedEvent(OnItemSavedPriceEdited)
					.AddTextRenderer(node => CurrencyWorks.CurrencyShortName, false)
					.AddSetter((cell, node) =>
					{
						cell.CellBackgroundGdk = node.Status == OnlineOrderTemplateItemStatus.PriceChanged
							? GdkColors.DangerBase
							: GdkColors.PrimaryBase;
					})
				.AddColumn("Скидка")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.GetCalculatedDiscount)
					.XAlign(0.5f)
					.Digits(2)
					.WidthChars(10)
					.AddTextRenderer(n => n.CalculatedDiscountValue.IsDiscountMoney
							? CurrencyWorks.CurrencyShortName
							: "%",
						false)
				.AddColumn("Сохр.\nскидка")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.GetSavedDiscount, OnItemSavedDiscountEdited)
					.XAlign(0.5f)
					.AddSetter((c, n) => c.Editable = true/*_canChangeDiscountValue*/)
					.AddSetter(
						(c, n) => c.Adjustment = n.IsDiscountInMoney
							? new Adjustment(0, 0, (double)(n.Price * n.Count), 1, 100, 1)
							: new Adjustment(0, 0, 100, 1, 100, 1)
					)
					.Digits(2)
					.WidthChars(10)
					.AddTextRenderer(n => n.IsDiscountInMoney
							? CurrencyWorks.CurrencyShortName
							: "%",
						false)
				.AddColumn("Скидка \nв рублях?")
					.HeaderAlignment(0.5f)
					.AddToggleRenderer(x => x.IsDiscountInMoney)
				
					.AddSetter((c, n) => c.Activatable = true/*_canChangeDiscountValue*/)
				.AddColumn("Основания скидок")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(x => x.DiscountReasonsNames)
					.XAlign(0.5f)
					.WrapMode(Pango.WrapMode.Word)
					.WrapWidth(350)
				.AddColumn("Сумма")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.Id == 0
						? "-"
						: CurrencyWorks.GetShortCurrencyString(node.CalculatedSum))
					.XAlign(0.5f)
				.AddColumn("Сохр.\nсумма")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => CurrencyWorks.GetShortCurrencyString(node.Sum))
					.XAlign(0.5f)
				.AddColumn("Статус")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.StatusText)
					.XAlign(0.5f)
					.WrapMode(Pango.WrapMode.Word)
					.WrapWidth(350)
					.AddSetter((cell, node) =>
					{
						cell.ForegroundGdk = node.Status != OnlineOrderTemplateItemStatus.Ok
							? GdkColors.DangerBase
							: _colorGreen;
					})
				.AddColumn("")
				;
			
			treeViewPromoSets.ColumnsConfig = config.Finish();
			treeViewPromoSets.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelectedPromoSet, w => w.SelectedRow)
				.AddBinding(vm => vm.PromoSets, w => w.ItemsDataSource)
				.InitializeFromSource();
		}

		private void ConfigureFreeRentPackagesWidgets()
		{
			ConfigureTreeFreeRentPackages();
			freeRentPackagesExpander.Expanded = ViewModel.CanExpandFreeRentPackages;
			
			btnFreeRentAdd.BindCommand(ViewModel.AddFreeRentPackageCommand);
			btnFreeRentRemove.BindCommand(
				ViewModel.RemoveFreeRentPackageCommand,
				() => treeViewFreeRentPackages.GetSelectedObjects<OnlineOrderTemplateFreeRentPackage>());
		}

		private void ConfigureTreeFreeRentPackages()
		{
			var config = FluentColumnsConfig<OnlineOrderTemplateFreeRentPackage>
				.Create()
				.AddColumn("№")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => ViewModel.FreeRentPackages.IndexOf(node) + 1)
					.XAlign(0.5f)
				.AddColumn("Наименование")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.FreeRentPackageName)
					.XAlign(0.5f)
				.AddColumn("Кол-во")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Count)
					.Editing(ViewModel.CanEditCountFreeRentPackage)
					.XAlign(0.5f)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Digits(0)
					.WidthChars(10)
				.AddColumn("Цена")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => CurrencyWorks.GetShortCurrencyString(node.CalculatedPrice))
					.XAlign(0.5f)
				.AddColumn("Сохр. цена")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Price)
					.WidthChars(12)
					.XAlign(0.5f)
					.Digits(2)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Editing(true)
					.AddSetter((c, node) => c.Editable = node.CanEditPrice)
					.EditedEvent(OnItemSavedPriceEdited)
					.AddTextRenderer(node => CurrencyWorks.CurrencyShortName, false)
					.AddSetter((cell, node) =>
					{
						cell.CellBackgroundGdk = node.Status == OnlineOrderTemplateItemStatus.PriceChanged
							? GdkColors.DangerBase
							: GdkColors.PrimaryBase;
					})
				.AddColumn("Скидка")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.GetCalculatedDiscount)
					.XAlign(0.5f)
					.Digits(2)
					.WidthChars(10)
					.AddTextRenderer(n => n.CalculatedDiscountValue.IsDiscountMoney
							? CurrencyWorks.CurrencyShortName
							: "%",
						false)
				.AddColumn("Сохр.\nскидка")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.GetSavedDiscount, OnItemSavedDiscountEdited, expand: false)
					.XAlign(0.5f)
					.Editing(false)
					.AddSetter(
						(c, n) => c.Adjustment = n.IsDiscountInMoney
							? new Adjustment(0, 0, (double)(n.Price * n.Count), 1, 100, 1)
							: new Adjustment(0, 0, 100, 1, 100, 1)
					)
					.Digits(2)
					.WidthChars(10)
					.AddTextRenderer(n => n.IsDiscountInMoney
							? CurrencyWorks.CurrencyShortName
							: "%",
						false)
				.AddColumn("Скидка \nв рублях?")
					.HeaderAlignment(0.5f)
					.AddToggleRenderer(x => x.IsDiscountInMoney)
					.Editing(false)
				.AddColumn("Основания скидок")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(x => x.DiscountReasonsNames)
					.XAlign(0.5f)
					.WrapMode(Pango.WrapMode.Word)
					.WrapWidth(350)
				.AddColumn("Сумма")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.Id == 0
						? "-"
						: CurrencyWorks.GetShortCurrencyString(node.CalculatedSum))
					.XAlign(0.5f)
				.AddColumn("Сохр.\nсумма")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => CurrencyWorks.GetShortCurrencyString(node.Sum), false)
					.XAlign(0.5f)
				.AddColumn("Статус")
					.HeaderAlignment(0.5f)
					.AddTextRenderer(node => node.StatusText)
					.XAlign(0.5f)
					.WrapMode(Pango.WrapMode.Word)
					.WrapWidth(350)
					.AddSetter((cell, node) =>
					{
						cell.ForegroundGdk = node.Status != OnlineOrderTemplateItemStatus.Ok
							? GdkColors.DangerBase
							: _colorGreen;
					})
				.AddColumn("")
				;
			
			treeViewFreeRentPackages.ColumnsConfig = config.Finish();
			treeViewFreeRentPackages.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.SelectedFreeRentPackage, w => w.SelectedRow)
				.AddBinding(vm => vm.FreeRentPackages, w => w.ItemsDataSource)
				.InitializeFromSource();
		}

		private void OnItemCountEdited(object o, EditedArgs args)
		{
			var stringCount = args.NewText.Replace(',', '.');
			decimal.TryParse(stringCount, NumberStyles.Any, CultureInfo.InvariantCulture, out var newCount);

			var node = GetItemNode(o, args);

			if(!(node is ISaleItem saleItem))
			{
				return;
			}

			ViewModel.SetCount(saleItem, newCount);
			var path = new TreePath(args.Path);
			treeViewSaleItems.YTreeModel.GetIter(out var iter, path);
			treeViewSaleItems.YTreeModel.Adapter.EmitRowChanged(path, iter);

			ItemCountChanged(saleItem);
		}

		private void OnItemSavedPriceEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newPrice);

			if(newPrice < 0)
			{
				newPrice = 0;
			}
			
			var node = GetItemNode(o, args);

			if(!(node is ISaleItem saleItem))
			{
				return;
			}
			
			ViewModel.SetPrice(saleItem, newPrice);
		}

		private void OnItemSavedDiscountEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newDiscount);
			var node = GetItemNode(o, args);
			
			if(!(node is IApplyDiscountReasonItem discountItem))
			{
				return;
			}
			
			ViewModel.SetCustomDiscount(
				discountItem,
				DiscountValue.Create(discountItem.DiscountData.IsDiscountMoney, newDiscount, newDiscount)
			);
		}

		private void ItemCountChanged(ISaleItem saleItem)
		{
			if(saleItem != null
				&& (saleItem is OnlineOrderTemplatePromoSet || saleItem is OnlineOrderTemplateSaleItem)
				//&& orderItem.Count > 0
				&& ViewModel.DeliveryPoint != null)
			{
				ViewModel.UpdateDeliveryCost();
			}
		}
		
		private object GetItemNode(object o, EditedArgs args)
		{
			object node = null;

			if(o is NodeCellRendererSpin<OnlineOrderTemplateSaleItem> spinSaleItem)
			{
				node = treeViewSaleItems.YTreeModel.NodeAtPath(new TreePath(args.Path));
			}
			else if(o is NodeCellRendererSpin<OnlineOrderTemplatePromoSet> promoSet)
			{
				node = treeViewPromoSets.YTreeModel.NodeAtPath(new TreePath(args.Path));
			}
			else if(o is NodeCellRendererSpin<OnlineOrderTemplateFreeRentPackage> freeRentPackage)
			{
				node = treeViewFreeRentPackages.YTreeModel.NodeAtPath(new TreePath(args.Path));
			}
			else
			{
				throw new NotImplementedException(
					$"{o.GetType()} не поддерживается для установки цены в шаблоне. Проверь метод {nameof(GetItemNode)}");
			}

			return node;
		}
	}
}
