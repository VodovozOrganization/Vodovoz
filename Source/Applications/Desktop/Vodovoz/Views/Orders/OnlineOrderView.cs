using System;
using System.Collections.Generic;
using System.Linq;
using Core.Infrastructure;
using Gamma.Binding;
using Gamma.Binding.Core.LevelTreeConfig;
using Gamma.ColumnConfig;
using Gamma.GtkWidgets;
using Microsoft.Extensions.Logging;
using NHibernate.Engine;
using Gtk;
using QS.Navigation;
using QS.Views;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Sale;
using Vodovoz.Domain.Client;
using Vodovoz.Domain.Orders;
using Vodovoz.Infrastructure;
using Vodovoz.ViewModels.ViewModels.Orders;
using VodovozBusiness.Nodes;

namespace Vodovoz.Views.Orders
{
	public partial class OnlineOrderView : ViewBase<OnlineOrderViewModel>
	{
		private yVBox _vBoxPromoSets;
		private yTreeView _treePromoSets;
		private ScrolledWindow _treePromoSetsWindow;
		
		public OnlineOrderView(OnlineOrderViewModel viewModel) : base(viewModel)
		{
			Build();
			Configure();
		}

		private void Configure()
		{
			ConfigureButtons();
			ConfigureInfo();
			ConfigureItemsWidgets();
			ConfigureTreeRentWidgets();
		}

		private void ConfigureButtons()
		{
			ConfigureManageButtons();
			ybuttonCallClient.BindCommand(ViewModel.CallClientCommand);
			buttonSave.BindCommand(ViewModel.AddOperatorCommentCommand);
			buttonAddFailedCallComment.BindCommand(ViewModel.AddFailedCallCommentCommand);
		}

		private void ConfigureManageButtons()
		{
			btnGetToWork.BindCommand(ViewModel.GetToWorkCommand);
			btnCreateOrder.Clicked += OnCreateOrderClicked;
			btnAssignCounterparty.BindCommand(ViewModel.OpenExternalCounterpartyMatchingCommand);
			btnCancel.BindCommand(ViewModel.CancelCommand);
			btnCancelOnlineOrder.BindCommand(ViewModel.CancelOnlineOrderCommand);

			ConfigureAutoOrderButtons();
			
			btnGetToWork.Binding
				.AddBinding(ViewModel, vm => vm.CanGetToWork, w => w.Sensitive)
				.InitializeFromSource();
			
			btnCreateOrder.Binding
				.AddBinding(ViewModel, vm => vm.CanCreateOrder, w => w.Sensitive)
				.InitializeFromSource();
			
			btnAssignCounterparty.Binding
				.AddBinding(ViewModel, vm => vm.CanOpenExternalCounterpartyMatching, w => w.Sensitive)
				.InitializeFromSource();
			
			btnCancelOnlineOrder.Binding
				.AddBinding(ViewModel, vm => vm.CanCancelOnlineOrder, w => w.Sensitive)
				.InitializeFromSource();
		}

		private void ConfigureAutoOrderButtons()
		{
			btnToOrderTemplate.BindCommand(ViewModel.OpenTemplateCommand);
			btnToOrderTemplate.Binding
				.AddBinding(ViewModel, vm => vm.CanOpenTemplate, w => w.Visible)
				.InitializeFromSource();
			
			var archiveTemplateButton = new yButton();
			archiveTemplateButton.Label = "Архивировать шаблон автозаказа";
			archiveTemplateButton.Show();
			
			archiveTemplateButton.BindCommand(ViewModel.ArchiveTemplateCommand);
			archiveTemplateButton.Binding
				.AddBinding(ViewModel, vm => vm.CanArchiveTemplate, w => w.Visible)
				.InitializeFromSource();

			var toPendingAutoOrderSettingsButton = new yButton();
			toPendingAutoOrderSettingsButton.Label = "Открыть настройку автозаказа";
			toPendingAutoOrderSettingsButton.Show();
			
			toPendingAutoOrderSettingsButton.BindCommand(ViewModel.ToSetupTemplateCommand);
			toPendingAutoOrderSettingsButton.Binding
				.AddBinding(ViewModel, vm => vm.IsAutoOrderOrSourceTemplateAutoOrder, w => w.Visible)
				.InitializeFromSource();
			
			var toWaitingForPaymentButton = new yButton();
			toWaitingForPaymentButton.Label = $"Открыть оплату на {ViewModel.AutoOrderPayTimeByOperatorMinutes} минут";
			toWaitingForPaymentButton.Show();
			
			toWaitingForPaymentButton.BindCommand(ViewModel.ToPayTemplateCommand);
			toWaitingForPaymentButton.Binding
				.AddBinding(ViewModel, vm => vm.IsAutoOrderOrSourceTemplateAutoOrder, w => w.Visible)
				.InitializeFromSource();

			hboxHandleButtons.Add(archiveTemplateButton);
			hboxHandleButtons.Add(toPendingAutoOrderSettingsButton);
			hboxHandleButtons.Add(toWaitingForPaymentButton);
			NotExpandWidget(archiveTemplateButton, hboxHandleButtons);
			NotExpandWidget(toPendingAutoOrderSettingsButton, hboxHandleButtons);
			NotExpandWidget(toWaitingForPaymentButton, hboxHandleButtons);
		}

		private void ConfigureInfo()
		{
			lblOnlineOrderWarnings.Binding
				.AddBinding(ViewModel, vm => vm.CanShowWarnings, w => w.Visible)
				.InitializeFromSource();
			textViewWarnings.Editable = false;
			textViewWarnings.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowWarnings, w => w.Visible)
				.AddBinding(vm => vm.ValidationErrors, w => w.Buffer.Text)
				.InitializeFromSource();
			GtkScrolledWarnings.Visible = ViewModel.CanShowWarnings;
			
			lblIdTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowId, w => w.Visible)
				.InitializeFromSource();
			lblId.Selectable = true;
			lblId.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowId, w => w.Visible)
				.AddBinding(vm => vm.IdToString, w => w.LabelProp)
				.InitializeFromSource();
			
			lblEmployeeWorkWithTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowEmployeeWorkWith, w => w.Visible)
				.InitializeFromSource();
			lblEmployeeWorkWith.Selectable = true;
			lblEmployeeWorkWith.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowEmployeeWorkWith, w => w.Visible)
				.AddBinding(vm => vm.EmployeeWorkWith, w => w.LabelProp)
				.InitializeFromSource();
			
			lblOrderTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowOrder, w => w.Visible)
				.InitializeFromSource();
			lblOrder.Selectable = true;
			lblOrder.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowOrder, w => w.Visible)
				.AddBinding(vm => vm.Orders, w => w.LabelProp)
				.InitializeFromSource();
			
			lblStatus.Binding
				.AddBinding(ViewModel, vm => vm.OnlineOrderStatusString, w => w.LabelProp)
				.InitializeFromSource();

			lblCounterparty.Selectable = true;
			lblCounterparty.Binding
				.AddBinding(ViewModel, vm => vm.Counterparty, w => w.LabelProp)
				.InitializeFromSource();

			entryDeliveryPoint.ViewModel = ViewModel.DeliveryPointViewModel;
			entryDeliveryPoint.Binding
				.AddBinding(ViewModel, vm => vm.CanChangeDeliveryPoint, w => w.ViewModel.IsEditable)
				.InitializeFromSource();

			chkIsSelfDelivery.Sensitive = false;
			chkIsSelfDelivery.Binding
				.AddBinding(ViewModel.Entity, e => e.IsSelfDelivery, w => w.Active)
				.InitializeFromSource();
			
			chkIsNeedConfirmationByCall.Sensitive = false;
			chkIsNeedConfirmationByCall.Binding
				.AddBinding(ViewModel.Entity, e => e.IsNeedConfirmationByCall, w => w.Active)
				.InitializeFromSource();
			
			chkIsTemplateOrder.Sensitive = false;
			chkIsTemplateOrder.Binding
				.AddBinding(ViewModel, vm => vm.IsTemplateOrder, w => w.Active)
				.InitializeFromSource();
			
			lblTemplateIdTitle.Binding
				.AddBinding(ViewModel, vm => vm.IsTemplateOrder, w => w.Visible)
				.InitializeFromSource();
			
			lblTemplateId.Binding
				.AddBinding(ViewModel, vm => vm.IsTemplateOrder, w => w.Visible)
				.AddBinding(ViewModel, vm => vm.TemplateIdString, w => w.LabelProp)
				.InitializeFromSource();
			
			lblSelfDeliveryGeoGroupTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowSelfDeliveryGeoGroup, w => w.Visible)
				.InitializeFromSource();
			lblSelfDeliveryGeoGroup.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowSelfDeliveryGeoGroup, w => w.Visible)
				.AddBinding(vm => vm.SelfDeliveryGeoGroup, w => w.LabelProp)
				.InitializeFromSource();
			
			lblPaymentType.Binding
				.AddBinding(ViewModel, vm => vm.OnlineOrderPaymentType, w => w.LabelProp)
				.InitializeFromSource();

			lblPaymentStatus.Binding
				.AddBinding(ViewModel, vm => vm.OnlineOrderPaymentStatus, w => w.LabelProp)
				.InitializeFromSource();

			lblOnlinePaymentTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowOnlinePayment, w => w.Visible)
				.InitializeFromSource();
			lblOnlinePayment.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowOnlinePayment, w => w.Visible)
				.AddBinding(vm => vm.OnlinePayment, w => w.LabelProp)
				.InitializeFromSource();
			
			lblOnlinePaymentSourceTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowOnlinePaymentSource, w => w.Visible)
				.InitializeFromSource();
			lblOnlinePaymentSource.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.CanShowOnlinePaymentSource, w => w.Visible)
				.AddBinding(vm => vm.OnlinePaymentSource, w => w.LabelProp)
				.InitializeFromSource();
			
			lblDeliveryDate.Binding
				.AddBinding(ViewModel, vm => vm.OnlineOrderDeliveryDate, w => w.LabelProp)
				.InitializeFromSource();
			
			lblDeliverySchedule.Binding
				.AddBinding(ViewModel, vm => vm.DeliverySchedule, w => w.LabelProp)
				.InitializeFromSource();

			chkIsFastDelivery.Sensitive = false;
			chkIsFastDelivery.Binding
				.AddBinding(ViewModel.Entity, e => e.IsFastDelivery, w => w.Active)
				.InitializeFromSource();

			textViewOnlineOrderComment.Editable = false;
			textViewOnlineOrderComment.Binding
				.AddBinding(ViewModel.Entity, e => e.OnlineOrderComment, w => w.Buffer.Text)
				.InitializeFromSource();
			
			lblContactPhoneTitle.Binding
				.AddBinding(ViewModel, vm => vm.CanShowContactPhone, w => w.Visible)
				.InitializeFromSource();
			lblContactPhone.Binding
				.AddBinding(ViewModel, vm => vm.CanShowContactPhone, w => w.Visible)
				.AddBinding(ViewModel.Entity, e => e.ContactPhone, w => w.LabelProp)
				.InitializeFromSource();
			
			lblCallBeforeArrivalMinutes.Binding
				.AddBinding(ViewModel, vm => vm.CallBeforeArrivalMinutes, w => w.LabelProp)
				.InitializeFromSource();
			
			cancellationReasonEntry.Binding
				.AddBinding(ViewModel, vm => vm.CanEditCancellationReason, w => w.Sensitive)
				.InitializeFromSource();
			cancellationReasonEntry.ViewModel = ViewModel.CancellationReasonViewModel;
			
			lblBottlesReturn.Binding
				.AddBinding(ViewModel, vm => vm.BottlesReturn, w => w.LabelProp)
				.InitializeFromSource();
			
			lblTrifle.Binding
				.AddBinding(ViewModel, vm => vm.Trifle, w => w.LabelProp)
				.InitializeFromSource();

			lblSum.Text = ViewModel.Entity.OnlineOrderSum.ToString("N2");

			ybuttonCopyOnlinePaymentNumber.Binding
				.AddBinding(ViewModel, vm => vm.CanShowOnlinePayment, w => w.Visible)
				.InitializeFromSource();

			ybuttonCopyContactPhone.Binding
				.AddBinding(ViewModel, vm => vm.CanShowContactPhone, w => w.Visible)
				.InitializeFromSource();
			ybuttonCallClient.Binding
				.AddBinding(ViewModel, vm => vm.CanCallClient, w => w.Sensitive)
				.InitializeFromSource();
			
			datepickerNextCallDate.Binding
				.AddBinding(ViewModel.Entity, e => e.NextCallDate, w => w.Date)
				.InitializeFromSource();

			yentryNewComment.Binding
				.AddBinding(ViewModel, vm => vm.NewComment, w => w.Text);

			textViewOnlineOrderOperatorComments.Editable = false;
			textViewOnlineOrderOperatorComments.Binding
				.AddSource(ViewModel)
				.AddBinding(vm => vm.OperatorsComments, w => w.Buffer.Text)
				.InitializeFromSource();
			
			ybuttonCopyOnlinePaymentNumber.Clicked += OnCopyOnlinePaymentNumberClicked;
			ybuttonCopyContactPhone.Clicked += OnCopyContactPhoneClicked;

			ConfigureAutoOrderChargeAttemptsWidgets();
		}

		private void ConfigureAutoOrderChargeAttemptsWidgets()
		{
			vboxAutoOrderChargeAttempts.Visible = ViewModel.IsTemplateOrder;
			vboxAutoOrderChargeAttempts.HeightRequest = 100;
			
			autoOrderChargeAttemptsTreeview.ColumnsConfig = FluentColumnsConfig<OnlineOrderPaymentByTokenChargeAttemptNode>
				.Create()
				.AddColumn("Дата и время")
					.AddTextRenderer(node => node.CreatedAt.ToString())
				.AddColumn("Номер\nпопытки")
					.AddNumericRenderer(node => node.Attempt)
				.AddColumn("Инициатор")
					.AddTextRenderer(node => node.InitiatorText)
				.AddColumn("Сумма")
					.AddNumericRenderer(node => node.Amount)
					.Digits(2)
				.AddColumn("Результат")
					.AddEnumRenderer(node => node.Result)
					.AddSetter((cell, node) =>
					{
						var color = GdkColors.SuccessText;
						
						if(node.Result != PaymentByTokenChargeOutcome.Charged)
						{
							color = GdkColors.DangerText;
						}

						cell.ForegroundGdk = color;
					})
				.AddColumn("Время оплаты")
					.AddTextRenderer(node => node.PaidDate.ToString())
				.AddColumn("Информация по отказу")
					.AddTextRenderer(node => node.DeclineText)
					.WrapMode(Pango.WrapMode.Word)
					.WidthChars(100)
				.AddColumn("")
				.Finish();

			autoOrderChargeAttemptsTreeview.ItemsDataSource = ViewModel.AutoOrderChargeAttempts;
		}

		private void ConfigureItemsWidgets()
		{
			lblOnlinePromoSets.Visible = ViewModel.CanShowPromoSetsWidgets;
			PromoItemsScrolledWindow.Visible = ViewModel.CanShowPromoItems;
			ConfigureTreePromoSetsWidgets();
			
			lblOnlineOrderItems.Visible = ViewModel.CanShowNotPromoItems;
			NotPromoItemsScrolledWindow.Visible = ViewModel.CanShowNotPromoItems;
			ConfigureTreeNotPromoItems();
		}

		private void ConfigureTreePromoSetsWidgets()
		{
			_vBoxPromoSets = new yVBox();
			vboxInfo.Remove(PromoItemsScrolledWindow);
			_vBoxPromoSets.Add(PromoItemsScrolledWindow);
			
			vboxInfo.Add(_vBoxPromoSets);
			var boxVBoxPromoSets = (Box.BoxChild)vboxInfo[_vBoxPromoSets];
			boxVBoxPromoSets.Position = 8;
			
			var onlineOrderV2ViewModel = ViewModel as OnlineOrderV2ViewModel;
			
			if(onlineOrderV2ViewModel != null)
			{
				ConfigureTreePromoSets(onlineOrderV2ViewModel);
			}
			else
			{
				ConfigureTreePromoItems();
			}
			
			_vBoxPromoSets.ShowAll();
			PromoItemsScrolledWindow.Visible = ViewModel.CanShowPromoItems;
			treeViewPromoItems.Visible = ViewModel.CanShowPromoItems;

			if(_treePromoSets != null)
			{
				var showPromoSets = onlineOrderV2ViewModel.CanShowPromoSets;
				_treePromoSets.Visible = showPromoSets;
				_treePromoSetsWindow.Visible = showPromoSets;
			}
		}

		private void ConfigureTreePromoItems()
		{
			treeViewPromoItems.ColumnsConfig = FluentColumnsConfig<OnlineOrderItem>.Create()
				.AddColumn("№")
					.AddNumericRenderer(node => ViewModel.OnlineOrderPromoItems.IndexOf(node) + 1)
				.AddColumn("Номенклатура")
					.AddTextRenderer(node => node.Nomenclature != null ? node.Nomenclature.Name : "Не указано")
				.AddColumn("Кол-во\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Count)
					.AddSetter((cell, node) =>
						cell.CellBackgroundGdk = node.Count != node.CountFromPromoSet ? GdkColors.DangerBase : GdkColors.PrimaryBase)
					.XAlign(0.5f)
				.AddColumn("Кол-во\n(в промонаборе)")
					.AddNumericRenderer(node => node.CountFromPromoSet)
					.XAlign(0.5f)
				.AddColumn("Цена\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Price)
					.AddSetter((cell, node) =>
						cell.CellBackgroundGdk = node.Price != node.NomenclaturePrice ? GdkColors.DangerBase : GdkColors.PrimaryBase)
					.XAlign(0.5f)
				.AddColumn("Цена(ДВ)")
					.AddNumericRenderer(node => node.NomenclaturePrice)
					.XAlign(0.5f)
				.AddColumn("Сумма\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Sum)
					.XAlign(0.5f)
				.AddColumn("Скидка\n(онлайн заказ)")
					.AddNumericRenderer(node => node.GetDiscount)
					.AddSetter((cell, node) =>
						{
							cell.CellBackgroundGdk = node.GetDiscount != node.DiscountFromPromoSet ? GdkColors.DangerBase : GdkColors.PrimaryBase;
						})
					.XAlign(0.5f)
				.AddColumn("Скидка\n(в промонаборе)")
					.AddNumericRenderer(node => node.DiscountFromPromoSet)
					.XAlign(0.5f)
				.AddColumn("Скидка в рублях?\n(онлайн заказ)")
					.AddToggleRenderer(node => node.IsDiscountInMoney)
					.Editing(false)
					.AddSetter((cell, node) =>
						cell.CellBackgroundGdk = node.IsDiscountInMoney != node.IsDiscountInMoneyFromPromoSet ? GdkColors.DangerBase : GdkColors.PrimaryBase)
				.AddColumn("Скидка в рублях?\n(в промонаборе)")
					.AddToggleRenderer(node => node.IsDiscountInMoneyFromPromoSet)
					.Editing(false)
				.AddColumn("Промонабор")
					.AddTextRenderer(node => node.PromoSet != null ? node.PromoSet.Name : string.Empty)
				.Finish();
			
			treeViewPromoItems.EnableGridLines = TreeViewGridLines.Both;
			treeViewPromoItems.ItemsDataSource = ViewModel.OnlineOrderPromoItems;
		}
		
		private void ConfigureTreePromoSets(OnlineOrderV2ViewModel viewModel)
		{
			_treePromoSets = new yTreeView();
			_treePromoSetsWindow = new ScrolledWindow();
			_treePromoSetsWindow.ShadowType = ShadowType.In;

			_treePromoSets.ColumnsConfig = FluentColumnsConfig<IOnlineOrderPromoSetInfo>.Create()
				.AddColumn("Промонабор/Товар")
					.AddTextRenderer(x => x.Name)
				.AddColumn("Количество")
					.AddNumericRenderer(x => x.Count)
					.XAlign(0.5f)
					.AddTextRenderer(x => x.PromoSetsCountMultiplierInfo)
				.AddColumn("Цена промонабора\n(онлайн заказ)")
					.AddTextRenderer(x => x is OnlineOrderPromoSetItemNode ? "-" : x.ReceivedPrice.ToString())
					.XAlign(0.5f)
					.AddSetter((cell, node) =>
					{
						if(node is OnlineOrderPromoSetNode && node.ReceivedPrice != node.RoundedOurPrice)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
						}
						else
						{
							cell.CellBackgroundGdk = GdkColors.PrimaryBase;
						}
					})
				.AddColumn("Цена товара\nпромонабора(ДВ)")
					.AddNumericRenderer(x => x is OnlineOrderPromoSetNode ? "-" : x.NomenclaturePrice.ToString())
					.XAlign(0.5f)
				.AddColumn("Скидка в рублях\nиз промонабора(ДВ)")
					.AddNumericRenderer(x =>
						x is OnlineOrderPromoSetNode
							? "-"
							: $"{x.OurDiscountMoneyFromPromoSet:N2}")
					.XAlign(0.5f)
				.AddColumn("Дополнительная\nскидка (онлайн заказ) P")
					.AddNumericRenderer(x =>
						x is OnlineOrderPromoSetItemNode
							? "-"
							: $"{x.ReceivedDiscountMoney:N2}")
					.AddSetter((cell, node) =>
					{
						if(node is OnlineOrderPromoSetNode
							&& node.ReceivedDiscountMoney != node.OurAdditionalDiscountMoney)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
						}
						else
						{
							cell.CellBackgroundGdk = GdkColors.PrimaryBase;
						}
					})
					.XAlign(0.5f)
				.AddColumn("Дополнительная\nскидка (ДВ)")
					.AddTextRenderer(x => $"{x.OurAdditionalDiscountMoney:N2}")
					.XAlign(0.5f)
				.AddColumn("Основания скидки")
					.AddTextRenderer(node => node.DiscountReasonNames)
					.AddSetter((cell, node) =>
					{
						if(node.OnlineOrderErrorState.HasValue
							&& node.OnlineOrderErrorState == OnlineOrderErrorState.WrongDiscountParametersOrIsNotApplicable)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
							return;
						}

						cell.CellBackgroundGdk = GdkColors.PrimaryBase;
					})
				.AddColumn("Сумма\n(онлайн заказ)")
					.AddTextRenderer(x => x is OnlineOrderPromoSetItemNode ? "-" : x.ReceivedSum.ToString())
					.XAlign(0.5f)
					.AddSetter((cell, node) =>
					{
						if(node is OnlineOrderPromoSetNode && node.ReceivedSum != node.OurSum)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
						}
						else
						{
							cell.CellBackgroundGdk = GdkColors.PrimaryBase;
						}
					})
				.AddColumn("Сумма(ДВ)")
					.AddNumericRenderer(x => x.OurSum)
					.XAlign(0.5f)
				.AddColumn("")
				.Finish();
			
			var levels = LevelConfigFactory
				.FirstLevel<OnlineOrderPromoSetNode, OnlineOrderPromoSetItemNode>(x => x.Items)
				.LastLevel(c => c.PromoSet)
				.EndConfig();
			_treePromoSets.YTreeModel = new LevelTreeModel<OnlineOrderPromoSetNode>(viewModel.OnlineOrderPromoSets, levels);
			_treePromoSets.EnableGridLines = TreeViewGridLines.Both;
			
			_treePromoSetsWindow.Add(_treePromoSets);
			_vBoxPromoSets.Add(_treePromoSetsWindow);
		}
		
		private void ConfigureTreeNotPromoItems()
		{
			treeViewNotPromoItems.ColumnsConfig = FluentColumnsConfig<OnlineOrderItem>.Create()
				.AddColumn("№")
					.AddNumericRenderer(node => ViewModel.OnlineOrderNotPromoItems.IndexOf(node) + 1)
				.AddColumn("Номенклатура")
					.AddTextRenderer(node => node.Nomenclature != null ? node.Nomenclature.Name : "Не указано")
				.AddColumn("Кол-во\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Count)
					.XAlign(0.5f)
				.AddColumn("Цена\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Price)
					.AddSetter((cell, node) =>
						cell.CellBackgroundGdk = node.Price != node.NomenclaturePrice ? GdkColors.DangerBase : GdkColors.PrimaryBase)
					.XAlign(0.5f)
				.AddColumn("Цена(ДВ)")
					.AddNumericRenderer(node => node.NomenclaturePrice)
					.XAlign(0.5f)
				.AddColumn("Скидка\n(онлайн заказ)")
					.AddNumericRenderer(node => node.GetDiscount)
					.AddSetter((cell, node) =>
					{
						if(node.OnlineOrderErrorState.HasValue
							&& node.OnlineOrderErrorState == OnlineOrderErrorState.WrongDiscountParametersOrIsNotApplicable)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
							return;
						}
						
						cell.CellBackgroundGdk = GdkColors.PrimaryBase;
					})
					.XAlign(0.5f)
				.AddColumn("Скидка\n(основание скидки)")
					.AddNumericRenderer(node => node.DiscountReasons.Any() ? node.GetDiscountFromDiscountReasons : 0)
					.XAlign(0.5f)
				.AddColumn("Скидка в рублях?\n(онлайн заказ)")
					.AddToggleRenderer(node => node.IsDiscountInMoney)
					.Editing(false)
					.AddSetter((cell, node) =>
					{
						if(node.DiscountReasons.Any() && (node.IsDiscountInMoney ^ node.IsDiscountInMoneyFromDiscountReasons))
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
							return;
						}
						else if(!node.DiscountReasons.Any() && node.IsDiscountInMoney)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
							return;
						}
						
						cell.CellBackgroundGdk = GdkColors.PrimaryBase;
					})
				.AddColumn("Скидка в рублях?\n(основание скидки)")
					.AddToggleRenderer(node => node.DiscountReasons.Any() && node.IsDiscountInMoneyFromDiscountReasons)
					.Editing(false)
				.AddColumn("Основания скидки")
					.AddTextRenderer(node => node.DiscountReasons.Any() ? node.DiscountReasonsNames : string.Empty)
					.AddSetter((cell, node) =>
					{
						if(node.OnlineOrderErrorState.HasValue
							&& node.OnlineOrderErrorState == OnlineOrderErrorState.WrongDiscountParametersOrIsNotApplicable)
						{
							cell.CellBackgroundGdk = GdkColors.DangerBase;
							return;
						}

						cell.CellBackgroundGdk = GdkColors.PrimaryBase;
					})
				.AddColumn("Сумма\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Sum)
					.XAlign(0.5f)
				.AddColumn("")
				.Finish();

			treeViewNotPromoItems.Visible = ViewModel.CanShowNotPromoItems;
			treeViewNotPromoItems.EnableGridLines = TreeViewGridLines.Both;
			treeViewNotPromoItems.ItemsDataSource = ViewModel.OnlineOrderNotPromoItems;
		}

		private void ConfigureTreeRentWidgets()
		{
			lblOnlineRentPackages.Visible = ViewModel.CanShowRentPackages;
			RentPackagesScrolledWindow.Visible = ViewModel.CanShowRentPackages;
			ConfigureTreeRentPackages();
		}

		private void ConfigureTreeRentPackages()
		{
			treeViewOnlineRentPackages.ColumnsConfig = FluentColumnsConfig<OnlineFreeRentPackage>.Create()
				.AddColumn("№")
					.AddNumericRenderer(node => ViewModel.OnlineRentPackages.IndexOf(node) + 1)
				.AddColumn("Аренда")
					.AddTextRenderer(node =>
						node.FreeRentPackage != null && node.FreeRentPackage.DepositService != null
							? node.FreeRentPackage.DepositService.Name
							: "Не указано")
				.AddColumn("Кол-во\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Count)
					.XAlign(0.5f)
				.AddColumn("Цена\n(онлайн заказ)")
					.AddNumericRenderer(node => node.Price)
					.AddSetter((cell, node) =>
						cell.CellBackgroundGdk = node.Price != node.FreeRentPackagePriceFromProgram ? GdkColors.DangerBase : GdkColors.PrimaryBase)
					.XAlign(0.5f)
				.AddColumn("Цена(ДВ)")
					.AddNumericRenderer(node => node.FreeRentPackagePriceFromProgram)
					.XAlign(0.5f)
				.AddColumn("")
				.Finish();

			treeViewOnlineRentPackages.Visible = ViewModel.CanShowRentPackages;
			treeViewOnlineRentPackages.EnableGridLines = TreeViewGridLines.Both;
			treeViewOnlineRentPackages.ItemsDataSource = ViewModel.OnlineRentPackages;
		}

		private void OnCreateOrderClicked(object sender, EventArgs e)
		{
			if(ViewModel.HasEmptyCounterpartyAndNotNullDataForMatching)
			{
				var externalCounterpartyMatching =
					ViewModel.ExternalCounterpartyMatchingRepository.GetExternalCounterpartyMatching(
							ViewModel.UoW,
							ViewModel.Entity.ExternalCounterpartyId.Value,
							ViewModel.Entity.ContactPhone)
						.FirstOrDefault();
						
				if(externalCounterpartyMatching != null)
				{
					if(externalCounterpartyMatching.Status == ExternalCounterpartyMatchingStatus.Processed)
					{
						ViewModel.Entity.Counterparty =
							ViewModel.UoW.GetById<Domain.Client.Counterparty>(
								externalCounterpartyMatching.AssignedExternalCounterparty.Phone.Counterparty.Id);
						ViewModel.Save(false);
					}
					else if(externalCounterpartyMatching.Status == ExternalCounterpartyMatchingStatus.AwaitingProcessing)
					{
						ViewModel.ShowMessage("Перед созданием заказа присвойте контрагента нажав по соответствующей кнопке");
						return;
					}
				}
			}

			var template = ViewModel.Entity.Template;

			if(template != null
				&& template.Status == OnlineOrderTemplateStatus.RequiresAttention)
			{
				ViewModel.ShowMessage(
					"Шаблон данного автозаказа, находится в состоянии требующем внимания. " +
					"Перед созданием заказа, нужно внести изменения в шаблон");
				
				return;
			}

			ViewModel.OrderCreatingState = true;
			OpenOrderDlgAndFillOnlineOrderData();
		}

		private void OpenOrderDlgAndFillOnlineOrderData()
		{
			var page = ViewModel.GtkTabsOpener.OpenOrderDlgForCopyOrderFromOnlineOrderByNavigator(ViewModel, ViewModel.Entity);

			if(page is null)
			{
				ViewModel.OrderCreatingState = false;
				return;
			}
			
			page.PageClosed += OnOrderTabClosed;
		}

		private void OnOrderTabClosed(object sender, EventArgs e)
		{
			var page = sender as ITdiPage;
			page.PageClosed -= OnOrderTabClosed;
			var dlg = page.TdiTab as OrderDlg;
			var orderId = dlg.Entity.Id;

			if(!ViewModel.UoW.Session.IsOpen)
			{
				ViewModel.Logger.LogError(
					"Закрытая сессия {SessionId} при попытке обновить данные онлайн заказа {OnlineOrderId} после выставления заказа {OrderId}",
					(ViewModel.UoW.Session as ISessionImplementor).SessionId,
					ViewModel.Entity.Id,
					orderId);
				
				return;
			}

			if(orderId > 0)
			{
				ViewModel.Logger.LogInformation(
					"Обновляем данные онлайн заказа {OnlineOrderId} после выставления заказа {OrderId}",
					ViewModel.Entity.Id,
					orderId);

				var savedOrder = ViewModel.UoW.GetById<Order>(orderId);
				IEnumerable<Order> orders = null;

				if(!string.IsNullOrWhiteSpace(savedOrder.OrderPartsIds))
				{
					orders = savedOrder.OrderPartsIds.ParseNumbers().Select(x => ViewModel.UoW.GetById<Order>(x)).ToList();
				}
				else
				{
					orders = new[] { savedOrder };
				}

				ViewModel.Entity.SetOrderPerformed(orders);
				ViewModel.TryPublishManagerProcessedAutoOrderNotification();

				ViewModel.Save(true);
			}
			
			ViewModel.OrderCreatingState = false;
		}

		private void OnCopyContactPhoneClicked(object sender, EventArgs e)
		{
			GetClipboard(Gdk.Selection.Clipboard).Text = ViewModel.Entity.ContactPhone ?? string.Empty;
		}

		private void OnCopyOnlinePaymentNumberClicked(object sender, EventArgs e)
		{
			GetClipboard(Gdk.Selection.Clipboard).Text = ViewModel.OnlinePayment ?? string.Empty;
		}

		//TODO можно вынести в методы расширения
		private void NotExpandWidget(Widget widget, Box box)
		{
			var boxChild = (Box.BoxChild)box[widget];
			boxChild.Expand = false;
			boxChild.Fill = false;
		}
	}
}
