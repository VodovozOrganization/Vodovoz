using System;
using Vodovoz.Settings.CustomerOrders;

namespace Vodovoz.Settings.Database.CustomerOrders
{
	public class CustomerOrdersApiSettings : ICustomerOrdersApiSettings
	{
		private readonly ISettingsController _settingsController;

		public CustomerOrdersApiSettings(ISettingsController settingsController)
		{
			_settingsController = settingsController ?? throw new ArgumentNullException(nameof(settingsController));
		}

		public string BaseUrl => _settingsController.GetStringValue("CustomerOrdersApi.BaseUrl");

		public string InternalToken => _settingsController.GetStringValue("CustomerOrdersApi.InternalToken");
	}
}
