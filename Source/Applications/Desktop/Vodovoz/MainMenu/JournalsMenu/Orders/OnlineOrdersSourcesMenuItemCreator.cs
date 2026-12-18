using System;
using Gtk;
using QS.Navigation;
using Vodovoz.ViewModels.Journals.JournalViewModels.Orders;
using Vodovoz.ViewModels.Journals.JournalViewModels.Payments;
using Vodovoz.ViewModels.Journals.JournalViewModels.Sale;

namespace Vodovoz.MainMenu.JournalsMenu.Orders
{
	/// <summary>
	/// Создатель меню Справочники - Заказы - ИПЗ
	/// </summary>
	public class OnlineOrdersSourcesMenuItemCreator : MenuItemCreator
	{
		private readonly ConcreteMenuItemCreator _concreteMenuItemCreator;
		private OrdersRatingsMenuItemCreator _ordersRatingsMenuItemCreator;

		public OnlineOrdersSourcesMenuItemCreator(
			ConcreteMenuItemCreator concreteMenuItemCreator,
			OrdersRatingsMenuItemCreator ordersRatingsMenuItemCreator)
		{
			_concreteMenuItemCreator = concreteMenuItemCreator ?? throw new ArgumentNullException(nameof(concreteMenuItemCreator));
			_ordersRatingsMenuItemCreator = ordersRatingsMenuItemCreator ?? throw new ArgumentNullException(nameof(ordersRatingsMenuItemCreator));
		}

		/// <inheritdoc/>
		public override MenuItem Create()
		{
			var onlineOrdersSourcesMenuItem = _concreteMenuItemCreator.CreateMenuItem("ИПЗ");
			var onlineOrdersSourcesMenu = new Menu();
			onlineOrdersSourcesMenuItem.Submenu = onlineOrdersSourcesMenu;
			
			onlineOrdersSourcesMenu.Add(_ordersRatingsMenuItemCreator.Create());
			onlineOrdersSourcesMenu.Add(
				_concreteMenuItemCreator.CreateMenuItem("Причины отмены онлайн заказов", OnOnlineOrdersCancellationReasonsPressed));
			onlineOrdersSourcesMenu.Add(
				_concreteMenuItemCreator.CreateMenuItem(
					"Причины архивации шаблонов автозаказов", OnOnlineOrdersTemplatesArchivingReasonsPressed));
			onlineOrdersSourcesMenu.Add(
				_concreteMenuItemCreator.CreateMenuItem(
					"Журнал действий над автозаказами", OnOnlineOrderTemplatesStatusChangedPressed));
			onlineOrdersSourcesMenu.Add(
				_concreteMenuItemCreator.CreateMenuItem(
					"Журнал списаний по автозаказам", OnPaymentsByTokenChargeAttemptsPressed));
			
			return onlineOrdersSourcesMenuItem;
		}

		/// <summary>
		/// Причины отмены онлайн заказов
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="e"></param>
		private void OnOnlineOrdersCancellationReasonsPressed(object sender, ButtonPressEventArgs e)
		{
			Startup.MainWin.NavigationManager.OpenViewModel<OnlineOrderCancellationReasonsJournalViewModel>(null, OpenPageOptions.IgnoreHash);
		}
		
		/// <summary>
		/// Причины архивации шаблонов автозаказов
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="e"></param>
		private void OnOnlineOrdersTemplatesArchivingReasonsPressed(object sender, ButtonPressEventArgs e)
		{
			Startup.MainWin.NavigationManager.OpenViewModel<OnlineOrdersTemplatesArchivingReasonsJournalViewModel>(
				null, OpenPageOptions.IgnoreHash);
		}
		
		/// <summary>
		/// Журнал действий над автозаказами
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="e"></param>
		private void OnOnlineOrderTemplatesStatusChangedPressed(object sender, ButtonPressEventArgs e)
		{
			Startup.MainWin.NavigationManager.OpenViewModel<OnlineOrderTemplatesStatusChangedJournalViewModel>(
				null, OpenPageOptions.IgnoreHash);
		}
		
		/// <summary>
		/// Журнал списаний по автозаказам
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="e"></param>
		private void OnPaymentsByTokenChargeAttemptsPressed(object sender, ButtonPressEventArgs e)
		{
			Startup.MainWin.NavigationManager.OpenViewModel<PaymentsByTokenChargeAttemptsJournalViewModel>(
				null, OpenPageOptions.IgnoreHash);
		}
	}
}
