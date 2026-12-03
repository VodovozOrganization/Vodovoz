using System;
using System.Globalization;
using System.Linq;
using Autofac;
using Gamma.ColumnConfig;
using Gamma.GtkWidgets;
using Gdk;
using Gtk;
using QS.Utilities;
using QS.ViewModels.Control.EEVM;
using QS.Views.GtkUI;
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
			enumCmbRepeatOnlineOrder.DefaultFirst = true;
			enumCmbRepeatOnlineOrder.ShowSpecialStateNot = false;
			enumCmbRepeatOnlineOrder.Binding
				.AddBinding(ViewModel, vm => vm.DeliveryScheduleType, w => w.SelectedItem)
				.InitializeFromSource();

			deliveryScheduleEntry.ViewModel = ViewModel.DeliveryScheduleEntryViewModel;
			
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

			//evmeContactPhone.;

			logisticsRequirementsView.ViewModel = ViewModel.LogisticsRequirementsViewModel;
			//UpdateEntityLogisticsRequirements();

			textViewComment.Editable = ViewModel.CanEdit;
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
			
			lblFirstDeliveryDateTitle.Binding
				.AddBinding(ViewModel, vm => vm.IsWeeklySchedule, w => w.Visible)
				.InitializeFromSource();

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
				.AddBinding(vm => vm.SelectedDayOfMonth, w => w.ValueAsInt)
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

			viewModel.IsEditable = ViewModel.CanEdit;

			return viewModel;
		}

		private void ConfigureGoodsTab()
		{
			ConfigureSaleItemsWidgets();
			ConfigurePromoSetsWidgets();
			ConfigureFreeRentPackagesWidgets();
			
			orderitemdiscountreasonsview1.ViewModel = ViewModel.DiscountReasonsViewModel;
			
			entryBottlesToReturn.Binding
				.AddBinding(ViewModel, vm => vm.BottlesReturn, w => w.Text, new NullableIntToStringConverter())
				.InitializeFromSource();
			
			spinBtnTrifle.Binding
				.AddBinding(ViewModel, vm => vm.Trifle, w => w.ValueAsDecimal)
				.InitializeFromSource();
		}

		private void ConfigureSaleItemsWidgets()
		{
			ConfigureTreeSaleItems();
			saleItemsExpander.Expanded = ViewModel.CanExpandSaleItems;
			
			btnAddGoods.BindCommand(ViewModel.AddForSaleCommand);
			
			/*btnRemoveGoods.BindCommand(
				ViewModel.RemoveSaleItemCommand,
				() => treeViewSaleItems.GetSelectedObjects<OnlineOrderTemplateSaleItem>());*/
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
					.AddNumericRenderer(node => node.Count, OnSaleItemCountEdited)
					.XAlign(0.5f)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.AddSetter((cell, node) => cell.Digits = node.Nomenclature.Unit == null ? 0 : (uint)node.Nomenclature.Unit.Digits)
					.AddSetter((cell, node) =>
					{
						cell.Editable = node.Nomenclature.Id != ViewModel.PaidDeliveryNomenclatureId
							&& node.Nomenclature.Id != ViewModel.FastDeliveryNomenclatureId;
					}).WidthChars(10);
				
			if(!ViewModel.IsNewEntity)
			{
				config
					.AddColumn("Цена")
						.HeaderAlignment(0.5f)
						.AddTextRenderer(node => node.Id == 0
							? "-"
							: CurrencyWorks.GetShortCurrencyString(node.CalculatedPrice))
						.XAlign(0.5f)
						.AddSetter((cell, node) =>
						{
							if(node.Id == 0)
							{
								return;
							}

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
						});
			}
					
			config
				.AddColumn("Сохр.\nцена")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Price)
					.XAlign(0.5f)
					.Digits(2)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Editing(true)
					.AddSetter((c, node) => c.Editable = node.CanEditPrice)
					.EditedEvent(OnSaleItemSavedPriceEdited)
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
					.AddNumericRenderer(node => node.GetSavedDiscount, OnSaleItemSavedDiscountEdited)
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
					.AddNumericRenderer(node => node.Count)
					.XAlign(0.5f)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Digits(0)
					.WidthChars(10);

			if(!ViewModel.IsNewEntity)
			{
				config
					.AddColumn("Цена")
						.HeaderAlignment(0.5f)
						.AddTextRenderer(node => node.Id == 0
							? "-"
							: CurrencyWorks.GetShortCurrencyString(node.CalculatedPrice))
						.XAlign(0.5f);
			}
			
			config
				.AddColumn("Сохр.\nцена")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Price)
					.XAlign(0.5f)
					.Digits(2)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0)).Editing(true)
					.AddSetter((c, node) => c.Editable = node.CanEditPrice)
					.EditedEvent(OnPromoSetSavedPriceEdited)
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
					.AddNumericRenderer(node => node.GetSavedDiscount, OnPromoSetSavedDiscountEdited)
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
						cell.CellBackgroundGdk = node.Status != OnlineOrderTemplateItemStatus.Ok
							? GdkColors.DangerBase
							: GdkColors.DarkGreen;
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
					.XAlign(0.5f)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Digits(0)
					.WidthChars(10);

			if(!ViewModel.IsNewEntity)
			{
				config
					.AddColumn("Цена")
						.HeaderAlignment(0.5f)
						.AddTextRenderer(node => node.Id == 0 ? "-" : CurrencyWorks.GetShortCurrencyString(node.CalculatedPrice))
						.XAlign(0.5f);
			}
					
			config
				.AddColumn("Сохр.\nцена")
					.HeaderAlignment(0.5f)
					.AddNumericRenderer(node => node.Price)
					.XAlign(0.5f)
					.Digits(2)
					.Adjustment(new Adjustment(0, 0, 1000000, 1, 100, 0))
					.Editing(true)
					.AddSetter((c, node) => c.Editable = node.CanEditPrice)
					.EditedEvent(OnRentPackageSavedPriceEdited)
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
					.AddNumericRenderer(node => node.GetSavedDiscount, OnRentPackageSavedDiscountEdited, expand: false)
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
						cell.CellBackgroundGdk = node.Status != OnlineOrderTemplateItemStatus.Ok
							? GdkColors.DangerBase
							: GdkColors.DarkGreen;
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
		
		private void OnSaleItemSavedPriceEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newPrice);
			var node = treeViewSaleItems.YTreeModel.NodeAtPath(new TreePath(args.Path));

			if(newPrice < 0)
			{
				newPrice = 0;
			}

			if(!(node is OnlineOrderTemplateSaleItem saleItem))
			{
				return;
			}
			
			ViewModel.SetPrice(saleItem, newPrice);
		}

		private void OnPromoSetSavedPriceEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newPrice);
			var node = treeViewPromoSets.YTreeModel.NodeAtPath(new TreePath(args.Path));

			if(newPrice < 0)
			{
				newPrice = 0;
			}

			if(!(node is OnlineOrderTemplatePromoSet templatePromoSet))
			{
				return;
			}
			
			//ViewModel.SetPrice(templatePromoSet, newPrice);
		}

		private void OnRentPackageSavedPriceEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newPrice);
			var node = treeViewFreeRentPackages.YTreeModel.NodeAtPath(new TreePath(args.Path));

			if(newPrice < 0)
			{
				newPrice = 0;
			}

			if(!(node is OnlineOrderTemplateFreeRentPackage templateFreeRentPackage))
			{
				return;
			}
			
			//ViewModel.SetPrice(templateFreeRentPackage, newPrice);
		}

		private void OnSaleItemCountEdited(object o, EditedArgs args)
		{
			var stringCount = args.NewText.Replace(',', '.');
			decimal.TryParse(stringCount, NumberStyles.Any, CultureInfo.InvariantCulture, out var newCount);
			var node = treeViewSaleItems.YTreeModel.NodeAtPath(new TreePath(args.Path));

			if(!(node is OnlineOrderTemplateSaleItem saleItem))
			{
				return;
			}

			ViewModel.SetCount(saleItem, newCount);
			var path = new TreePath(args.Path);
			treeViewSaleItems.YTreeModel.GetIter(out var iter, path);
			treeViewSaleItems.YTreeModel.Adapter.EmitRowChanged(path, iter);

			OrderItemCountChanged(saleItem);
		}
		
		private void OnSaleItemSavedDiscountEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newDiscount);
			var node = treeViewSaleItems.YTreeModel.NodeAtPath(new TreePath(args.Path));
			
			if(!(node is IApplyDiscountReasonItem discountItem))
			{
				return;
			}
			
			ViewModel.SetCustomDiscount(
				discountItem,
				DiscountValue.Create(discountItem.DiscountData.IsDiscountMoney, newDiscount, newDiscount)
			);
		}
		
		private void OnPromoSetSavedDiscountEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newDiscount);
			var node = treeViewPromoSets.YTreeModel.NodeAtPath(new TreePath(args.Path));
			
			if(!(node is IApplyDiscountReasonItem discountItem))
			{
				return;
			}
			
			ViewModel.SetCustomDiscount(
				discountItem,
				DiscountValue.Create(discountItem.DiscountData.IsDiscountMoney, newDiscount, newDiscount)
			);
		}
		
		private void OnRentPackageSavedDiscountEdited(object o, EditedArgs args)
		{
			var stringPrice = args.NewText.Replace(',', '.');
			decimal.TryParse(stringPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var newDiscount);
			var node = treeViewFreeRentPackages.YTreeModel.NodeAtPath(new TreePath(args.Path));
			
			if(!(node is IApplyDiscountReasonItem discountItem))
			{
				return;
			}
			
			ViewModel.SetCustomDiscount(
				discountItem,
				DiscountValue.Create(discountItem.DiscountData.IsDiscountMoney, newDiscount, newDiscount)
			);
		}

		private void OrderItemCountChanged(OnlineOrderTemplateSaleItem saleItem)
		{
			if(saleItem != null
				//&& orderItem.Count > 0
				&& ViewModel.DeliveryPoint != null)
			{
				ViewModel.UpdateDeliveryCost();
			}
		}
	}
}
