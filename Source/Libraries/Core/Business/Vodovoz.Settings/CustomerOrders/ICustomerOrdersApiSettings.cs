namespace Vodovoz.Settings.CustomerOrders
{
	public interface ICustomerOrdersApiSettings
	{
		string BaseUrl { get; }

		string InternalToken { get; }
	}
}
